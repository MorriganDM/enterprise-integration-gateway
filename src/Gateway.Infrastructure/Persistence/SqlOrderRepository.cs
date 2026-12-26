using System.Data;
using Gateway.Application;
using Gateway.Application.Abstractions;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;
using Microsoft.Data.SqlClient;

namespace Gateway.Infrastructure.Persistence;

public sealed class SqlOrderRepository : IOrderRepository
{
    private static readonly TimeSpan OperationBudget = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan CleanupBudget = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ReconciliationBudget = TimeSpan.FromSeconds(2);
    private const int CommandTimeoutSeconds = 5;
    private const string ExternalIdConstraintName = "UQ_Orders_ExternalId";

    private const string SnapshotByExternalIdSql = """
        SELECT
            o.Id,
            o.ExternalId,
            o.CustomerName,
            o.OrderDate,
            o.TotalAmount,
            o.ImportedAt,
            i.Id,
            i.LineNumber,
            i.ProductCode,
            i.Quantity,
            i.UnitPrice
        FROM dbo.Orders AS o
        LEFT JOIN dbo.OrderItems AS i ON i.OrderId = o.Id
        WHERE o.ExternalId = @ExternalId
        ORDER BY i.LineNumber ASC;
        """;

    private const string SnapshotByIdSql = """
        SELECT
            o.Id,
            o.ExternalId,
            o.CustomerName,
            o.OrderDate,
            o.TotalAmount,
            o.ImportedAt,
            i.Id,
            i.LineNumber,
            i.ProductCode,
            i.Quantity,
            i.UnitPrice
        FROM dbo.Orders AS o
        LEFT JOIN dbo.OrderItems AS i ON i.OrderId = o.Id
        WHERE o.Id = @Id
        ORDER BY i.LineNumber ASC;
        """;

    private readonly string _connectionString;
    private readonly Func<SqlTransaction, CancellationToken, Task> _commitAsync;

    public SqlOrderRepository(string connectionString)
        : this(connectionString, CommitTransactionAsync)
    {
    }

    internal SqlOrderRepository(
        string connectionString,
        Func<SqlTransaction, CancellationToken, Task> commitAsync)
    {
        _connectionString = ValidateAndNormalizeConnectionString(connectionString);
        ArgumentNullException.ThrowIfNull(commitAsync);
        _commitAsync = commitAsync;
    }

    public Task<OrderSnapshot?> FindByExternalIdAsync(
        ExternalOrderId id,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ExecuteReadOperationAsync(
            (connection, token) => ReadSnapshotAsync(
                connection,
                transaction: null,
                SnapshotByExternalIdSql,
                command => AddNVarChar(command, "@ExternalId", 50, id.Value),
                token),
            cancellationToken);
    }

    public Task<OrderSnapshot?> GetByIdAsync(long id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(id), "Order ID must be positive.");
        }

        return ExecuteReadOperationAsync(
            (connection, token) => ReadSnapshotAsync(
                connection,
                transaction: null,
                SnapshotByIdSql,
                command => command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id,
                token),
            cancellationToken);
    }

    public async Task<OrderPage> ListAsync(
        OrderListQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        using var budget = new CancellationTokenSource(OperationBudget);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            budget.Token);

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(operation.Token).ConfigureAwait(false);
            await using var transaction = (SqlTransaction)await connection
                .BeginTransactionAsync(IsolationLevel.Serializable, operation.Token)
                .ConfigureAwait(false);

            long totalCount;
            await using (var countCommand = new SqlCommand(
                "SELECT COUNT_BIG(*) FROM dbo.Orders;",
                connection,
                transaction)
            {
                CommandTimeout = CommandTimeoutSeconds
            })
            {
                totalCount = (long)(await countCommand.ExecuteScalarAsync(operation.Token)
                    .ConfigureAwait(false) ?? 0L);
            }

            var summaries = new List<OrderSummary>(query.PageSize);
            const string pageSql = """
                SELECT Id, ExternalId, CustomerName, OrderDate, TotalAmount, ImportedAt
                FROM dbo.Orders
                ORDER BY ImportedAt DESC, Id DESC
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
                """;

            await using (var pageCommand = new SqlCommand(pageSql, connection, transaction)
            {
                CommandTimeout = CommandTimeoutSeconds
            })
            {
                pageCommand.Parameters.Add("@Offset", SqlDbType.BigInt).Value = query.Offset;
                pageCommand.Parameters.Add("@PageSize", SqlDbType.Int).Value = query.PageSize;

                await using var reader = await pageCommand.ExecuteReaderAsync(operation.Token)
                    .ConfigureAwait(false);
                while (await reader.ReadAsync(operation.Token).ConfigureAwait(false))
                {
                    summaries.Add(new OrderSummary(
                        reader.GetInt64(0),
                        ExternalOrderId.Create(reader.GetString(1)),
                        reader.GetString(2),
                        ToUtcOffset(reader.GetDateTime(3)),
                        reader.GetDecimal(4),
                        ToUtcOffset(reader.GetDateTime(5))));
                }
            }

            await transaction.CommitAsync(operation.Token).ConfigureAwait(false);
            return new OrderPage(query, summaries, totalCount);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw Failure(
                OrderPersistenceFailureKind.Unavailable,
                "The database operation exceeded its time budget.",
                exception);
        }
        catch (SqlException exception)
        {
            throw ClassifySqlFailure(exception);
        }
    }

    public async Task<StoreOrderResult> StoreIfAbsentAsync(
        ValidatedOrder order,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);

        using var budget = new CancellationTokenSource(OperationBudget);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            budget.Token);

        OrderSnapshot? createdSnapshot = null;
        SqlException? externalIdConflict = null;
        Exception? commitFailure = null;

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(operation.Token).ConfigureAwait(false);
            await using var transaction = (SqlTransaction)await connection
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, operation.Token)
                .ConfigureAwait(false);

            try
            {
                HeaderInsertResult header;
                try
                {
                    header = await InsertOrderHeaderAsync(
                        connection,
                        transaction,
                        order,
                        operation.Token).ConfigureAwait(false);
                }
                catch (SqlException exception) when (IsExternalIdConflict(exception))
                {
                    externalIdConflict = exception;
                    await TryRollbackAsync(transaction).ConfigureAwait(false);
                    header = default;
                }

                if (externalIdConflict is null)
                {
                    var itemIds = await InsertOrderItemsAsync(
                        connection,
                        transaction,
                        order.Items,
                        header.OrderId,
                        operation.Token).ConfigureAwait(false);

                    operation.Token.ThrowIfCancellationRequested();

                    try
                    {
                        await _commitAsync(transaction, budget.Token).ConfigureAwait(false);
                    }
                    catch (Exception exception)
                    {
                        commitFailure = exception;
                    }

                    if (commitFailure is null)
                    {
                        createdSnapshot = CreateSnapshot(order, header, itemIds);
                    }
                }
            }
            catch (Exception exception) when (externalIdConflict is null && commitFailure is null)
            {
                await TryRollbackAsync(transaction).ConfigureAwait(false);
                throw MapWriteFailure(exception, cancellationToken);
            }
        }
        catch (OrderPersistenceException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (externalIdConflict is null && commitFailure is null)
        {
            throw MapWriteFailure(exception, cancellationToken);
        }

        if (createdSnapshot is not null)
        {
            return StoreOrderResult.Created(createdSnapshot);
        }

        if (externalIdConflict is not null)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            var winner = await TryReadReconciliationSnapshotAsync(
                order.ExternalId,
                budget.Token,
                cancellationToken).ConfigureAwait(false);

            if (winner is not null)
            {
                return StoreOrderResult.AlreadyExists(winner);
            }

            throw Failure(
                OrderPersistenceFailureKind.IntegrityViolation,
                "The external ID uniqueness conflict did not resolve to a readable persisted order.");
        }

        if (commitFailure is not null)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            var winner = await TryReadReconciliationSnapshotAsync(
                order.ExternalId,
                budget.Token,
                cancellationToken).ConfigureAwait(false);

            if (winner is not null)
            {
                return StoreOrderResult.AlreadyExists(winner);
            }

            throw Failure(
                OrderPersistenceFailureKind.CommitOutcomeUnknown,
                "The commit outcome could not be confirmed. Retry the same canonical external ID.");
        }

        throw Failure(
            OrderPersistenceFailureKind.Unexpected,
            "The persistence operation completed without a result.");
    }

    internal static string ValidateAndNormalizeConnectionString(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        var builder = new SqlConnectionStringBuilder(connectionString);

        if (builder.Encrypt != SqlConnectionEncryptOption.Mandatory || builder.TrustServerCertificate)
        {
            throw new ArgumentException(
                "The SQL connection must set Encrypt=True and TrustServerCertificate=False.",
                nameof(connectionString));
        }

        builder.ConnectTimeout = 5;
        builder.PersistSecurityInfo = false;
        return builder.ConnectionString;
    }

    private async Task<T> ExecuteReadOperationAsync<T>(
        Func<SqlConnection, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        using var budget = new CancellationTokenSource(OperationBudget);
        using var operationToken = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            budget.Token);

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(operationToken.Token).ConfigureAwait(false);
            return await operation(connection, operationToken.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw Failure(
                OrderPersistenceFailureKind.Unavailable,
                "The database operation exceeded its time budget.",
                exception);
        }
        catch (SqlException exception)
        {
            throw ClassifySqlFailure(exception);
        }
    }

    private async Task<OrderSnapshot?> ReadSnapshotAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        string commandText,
        Action<SqlCommand> configureParameters,
        CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand(commandText, connection, transaction)
        {
            CommandTimeout = CommandTimeoutSeconds
        };
        configureParameters(command);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var orderId = reader.GetInt64(0);
        var externalId = ExternalOrderId.Create(reader.GetString(1));
        var customerName = reader.GetString(2);
        var orderDate = ToUtcOffset(reader.GetDateTime(3));
        var totalAmount = reader.GetDecimal(4);
        var importedAt = ToUtcOffset(reader.GetDateTime(5));
        var items = new List<OrderItemSnapshot>();

        do
        {
            if (!reader.IsDBNull(6))
            {
                items.Add(new OrderItemSnapshot(
                    reader.GetInt64(6),
                    reader.GetByte(7),
                    reader.GetString(8),
                    reader.GetInt32(9),
                    reader.GetDecimal(10)));
            }
        }
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false));

        return new OrderSnapshot(
            orderId,
            externalId,
            customerName,
            orderDate,
            totalAmount,
            importedAt,
            items);
    }

    private async Task<HeaderInsertResult> InsertOrderHeaderAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        ValidatedOrder order,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.Orders (ExternalId, CustomerName, OrderDate, TotalAmount)
            OUTPUT INSERTED.Id, INSERTED.ImportedAt
            VALUES (@ExternalId, @CustomerName, @OrderDate, @TotalAmount);
            """;

        await using var command = new SqlCommand(sql, connection, transaction)
        {
            CommandTimeout = CommandTimeoutSeconds
        };
        AddNVarChar(command, "@ExternalId", 50, order.ExternalId.Value);
        AddNVarChar(command, "@CustomerName", 200, order.CustomerName);

        var dateParameter = command.Parameters.Add("@OrderDate", SqlDbType.DateTime2);
        dateParameter.Scale = 3;
        dateParameter.Value = order.OrderDate.UtcDateTime;

        AddDecimal(command, "@TotalAmount", order.TotalAmount);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            throw Failure(
                OrderPersistenceFailureKind.Unexpected,
                "SQL Server did not return the inserted order header.");
        }

        return new HeaderInsertResult(reader.GetInt64(0), ToUtcOffset(reader.GetDateTime(1)));
    }

    private static async Task<IReadOnlyList<long>> InsertOrderItemsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        IReadOnlyList<ValidatedOrderItem> items,
        long orderId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @InsertedIds TABLE (Id BIGINT NOT NULL);

            INSERT INTO dbo.OrderItems (OrderId, LineNumber, ProductCode, Quantity, UnitPrice)
            OUTPUT INSERTED.Id INTO @InsertedIds (Id)
            VALUES (@OrderId, @LineNumber, @ProductCode, @Quantity, @UnitPrice);

            SELECT Id FROM @InsertedIds;
            """;

        var ids = new List<long>(items.Count);
        foreach (var item in items)
        {
            await using var command = new SqlCommand(sql, connection, transaction)
            {
                CommandTimeout = CommandTimeoutSeconds
            };
            command.Parameters.Add("@OrderId", SqlDbType.BigInt).Value = orderId;
            command.Parameters.Add("@LineNumber", SqlDbType.TinyInt).Value = item.LineNumber;
            AddNVarChar(command, "@ProductCode", 50, item.ProductCode);
            command.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Quantity;
            AddDecimal(command, "@UnitPrice", item.UnitPrice);

            var insertedId = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (insertedId is not long itemId)
            {
                throw Failure(
                    OrderPersistenceFailureKind.Unexpected,
                    "SQL Server did not return the inserted order item ID.");
            }

            ids.Add(itemId);
        }

        return ids;
    }

    private async Task<OrderSnapshot?> TryReadReconciliationSnapshotAsync(
        ExternalOrderId externalId,
        CancellationToken operationBudgetToken,
        CancellationToken callerToken)
    {
        using var timeout = new CancellationTokenSource(ReconciliationBudget);
        using var reconciliation = CancellationTokenSource.CreateLinkedTokenSource(
            operationBudgetToken,
            callerToken,
            timeout.Token);

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(reconciliation.Token).ConfigureAwait(false);
            return await ReadSnapshotAsync(
                connection,
                transaction: null,
                SnapshotByExternalIdSql,
                command => AddNVarChar(command, "@ExternalId", 50, externalId.Value),
                reconciliation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (SqlException)
        {
            return null;
        }
    }

    private static OrderSnapshot CreateSnapshot(
        ValidatedOrder order,
        HeaderInsertResult header,
        IReadOnlyList<long> itemIds)
    {
        var snapshots = new OrderItemSnapshot[order.Items.Count];
        for (var index = 0; index < order.Items.Count; index++)
        {
            var item = order.Items[index];
            snapshots[index] = new OrderItemSnapshot(
                itemIds[index],
                item.LineNumber,
                item.ProductCode,
                item.Quantity,
                item.UnitPrice);
        }

        return new OrderSnapshot(
            header.OrderId,
            order.ExternalId,
            order.CustomerName,
            order.OrderDate,
            order.TotalAmount,
            header.ImportedAt,
            snapshots);
    }

    private static async Task TryRollbackAsync(SqlTransaction transaction)
    {
        using var cleanup = new CancellationTokenSource(CleanupBudget);
        try
        {
            await transaction.RollbackAsync(cleanup.Token).ConfigureAwait(false);
        }
        catch
        {
            // Keep the original persistence failure. The transaction and connection are disposed by the caller.
        }
    }

    private static void AddNVarChar(SqlCommand command, string name, int size, string value)
    {
        command.Parameters.Add(name, SqlDbType.NVarChar, size).Value = value;
    }

    private static void AddDecimal(SqlCommand command, string name, decimal value)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
        parameter.Precision = 19;
        parameter.Scale = 4;
        parameter.Value = value;
    }

    private static DateTimeOffset ToUtcOffset(DateTime value) =>
        new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static bool IsExternalIdConflict(SqlException exception) =>
        (exception.Number is 2601 or 2627) &&
        exception.Errors.Cast<SqlError>().Any(error =>
            error.Message.Contains(ExternalIdConstraintName, StringComparison.Ordinal));

    private static OrderPersistenceException MapWriteFailure(
        Exception exception,
        CancellationToken callerToken)
    {
        if (callerToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(
                "The database operation was canceled by the caller.",
                exception,
                callerToken);
        }

        if (exception is SqlException sqlException)
        {
            return ClassifySqlFailure(sqlException);
        }

        if (exception is OperationCanceledException or TimeoutException)
        {
            return Failure(
                OrderPersistenceFailureKind.Unavailable,
                "The database operation exceeded its time budget.");
        }

        return Failure(
            OrderPersistenceFailureKind.Unexpected,
            "An unexpected persistence failure occurred.");
    }

    private static OrderPersistenceException ClassifySqlFailure(SqlException exception)
    {
        if (exception.Errors.Cast<SqlError>().Any(error => error.Number is 2601 or 2627 or 547))
        {
            return Failure(
                OrderPersistenceFailureKind.IntegrityViolation,
                "The database rejected an integrity constraint.");
        }

        if (exception.IsTransient || exception.Errors.Cast<SqlError>().Any(error => error.Number == -2))
        {
            return Failure(
                OrderPersistenceFailureKind.Unavailable,
                "The database is unavailable or exceeded its operation deadline.");
        }

        return Failure(
            OrderPersistenceFailureKind.Unexpected,
            "An unexpected persistence failure occurred.");
    }

    private static OrderPersistenceException Failure(
        OrderPersistenceFailureKind kind,
        string message,
        Exception? innerException = null) =>
        new(kind, message, innerException);

    private static Task CommitTransactionAsync(
        SqlTransaction transaction,
        CancellationToken cancellationToken) =>
        transaction.CommitAsync(cancellationToken);

    private readonly record struct HeaderInsertResult(long OrderId, DateTimeOffset ImportedAt);
}
