using Gateway.Application;
using Gateway.Application.Orders;
using Gateway.Domain.Orders;
using Gateway.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Gateway.Database.IntegrationTests;

[Collection(SqlServerDatabaseCollection.Name)]
public sealed class SqlOrderRepositoryTests(SqlServerDatabaseFixture fixture)
{
    private SqlOrderRepository Repository => new(fixture.RequiredRuntimeConnectionString);

    [SqlServerFact]
    public async Task Store_round_trips_money_utc_and_ordered_repeated_product_lines()
    {
        var externalId = NewExternalId();
        var order = CreateOrder(
            externalId,
            "Precision test",
            30.3750m,
            ValidatedOrderItem.Create(1, "REPEAT-01", 1, 30.3750m),
            ValidatedOrderItem.Create(2, "REPEAT-01", 1, 0m));

        var result = await Repository.StoreIfAbsentAsync(order, CancellationToken.None);

        Assert.Equal(StoreOrderStatus.Created, result.Status);
        Assert.Equal(30.3750m, result.Snapshot.TotalAmount);
        Assert.Equal(TimeSpan.Zero, result.Snapshot.OrderDate.Offset);
        Assert.Equal(TimeSpan.Zero, result.Snapshot.ImportedAt.Offset);
        Assert.Equal(0, result.Snapshot.ImportedAt.Ticks % TimeSpan.TicksPerMillisecond);
        Assert.Collection(
            result.Snapshot.Items,
            item =>
            {
                Assert.Equal((byte)1, item.LineNumber);
                Assert.Equal("REPEAT-01", item.ProductCode);
                Assert.Equal(30.3750m, item.UnitPrice);
                Assert.True(item.Id > 0);
            },
            item =>
            {
                Assert.Equal((byte)2, item.LineNumber);
                Assert.Equal("REPEAT-01", item.ProductCode);
                Assert.Equal(0m, item.UnitPrice);
                Assert.True(item.Id > 0);
            });

        var byExternalId = await Repository.FindByExternalIdAsync(order.ExternalId, CancellationToken.None);
        var byId = await Repository.GetByIdAsync(result.Snapshot.Id, CancellationToken.None);
        AssertSnapshotEquals(result.Snapshot, byExternalId);
        AssertSnapshotEquals(result.Snapshot, byId);
    }

    [SqlServerFact]
    public async Task Store_accepts_the_decimal_19_4_upper_bound_without_rounding()
    {
        const decimal maximum = 999999999999999.9999m;
        var order = CreateOrder(
            NewExternalId(),
            "Upper boundary",
            maximum,
            ValidatedOrderItem.Create(1, "BOUNDARY", 1, maximum));

        var result = await Repository.StoreIfAbsentAsync(order, CancellationToken.None);

        Assert.Equal(StoreOrderStatus.Created, result.Status);
        Assert.Equal(maximum, result.Snapshot.TotalAmount);
        Assert.Equal(maximum, Assert.Single(result.Snapshot.Items).UnitPrice);
    }

    [Fact]
    public void Domain_rejects_nonzero_fifth_decimal_and_overflow_before_sql()
    {
        Assert.Throws<OrderValidationException>(() =>
            ValidatedOrderItem.Create(1, "PRECISION", 1, 30.37501m));

        Assert.Throws<OrderValidationException>(() =>
            ValidatedOrderItem.Create(1, "OVERFLOW", 1, 1000000000000000m));

        var trailingZeroItem = ValidatedOrderItem.Create(1, "TRAILING-ZERO", 1, 30.375000m);
        var valid = CreateOrder("EIGTEST-TRAILING-ZERO", "Trailing zeros", 30.3750m, trailingZeroItem);
        Assert.Equal(30.3750m, valid.TotalAmount);
    }

    [SqlServerFact]
    public async Task Schema_enforces_canonical_ids_foreign_key_checks_and_line_uniqueness()
    {
        var stored = (await Repository.StoreIfAbsentAsync(
            CreateOrder(
                NewExternalId(),
                "Constraint baseline",
                1m,
                ValidatedOrderItem.Create(1, "CONSTRAINT-1", 1, 1m)),
            CancellationToken.None)).Snapshot;

        foreach (var invalidExternalId in new[] { "", "lowercase", "TRAILING ", "NONASCII-Ç", "HAS_UNDERSCORE" })
        {
            await AssertConstraintErrorAsync(
                "INSERT INTO dbo.Orders (ExternalId, CustomerName, OrderDate, TotalAmount) " +
                "VALUES (@ExternalId, N'Constraint rejection', '2026-12-27T14:30:00', 0);",
                command => command.Parameters.Add("@ExternalId", System.Data.SqlDbType.NVarChar, 50).Value = invalidExternalId,
                547,
                "CK_Orders_ExternalId_Canonical");
        }

        await AssertConstraintErrorAsync(
            "INSERT INTO dbo.OrderItems (OrderId, LineNumber, ProductCode, Quantity, UnitPrice) " +
            "VALUES (@OrderId, 1, N'ORPHAN', 1, 0);",
            command => command.Parameters.Add("@OrderId", System.Data.SqlDbType.BigInt).Value = long.MaxValue,
            547,
            "FK_OrderItems_Orders");

        await AssertConstraintErrorAsync(
            "UPDATE dbo.Orders SET TotalAmount = -1 WHERE Id = @Id;",
            command => command.Parameters.Add("@Id", System.Data.SqlDbType.BigInt).Value = stored.Id,
            547,
            "CK_Orders_TotalAmount_Nonnegative");

        await AssertConstraintErrorAsync(
            "INSERT INTO dbo.OrderItems (OrderId, LineNumber, ProductCode, Quantity, UnitPrice) " +
            "VALUES (@OrderId, 2, N'BAD-QUANTITY', 0, 0);",
            command => command.Parameters.Add("@OrderId", System.Data.SqlDbType.BigInt).Value = stored.Id,
            547,
            "CK_OrderItems_Quantity_Positive");

        await AssertConstraintErrorAsync(
            "INSERT INTO dbo.OrderItems (OrderId, LineNumber, ProductCode, Quantity, UnitPrice) " +
            "VALUES (@OrderId, 2, N'BAD-PRICE', 1, -1);",
            command => command.Parameters.Add("@OrderId", System.Data.SqlDbType.BigInt).Value = stored.Id,
            547,
            "CK_OrderItems_UnitPrice_Nonnegative");

        await AssertConstraintErrorAsync(
            "INSERT INTO dbo.OrderItems (OrderId, LineNumber, ProductCode, Quantity, UnitPrice) " +
            "VALUES (@OrderId, 0, N'BAD-LINE', 1, 0);",
            command => command.Parameters.Add("@OrderId", System.Data.SqlDbType.BigInt).Value = stored.Id,
            547,
            "CK_OrderItems_LineNumber_Range");

        await AssertConstraintErrorAsync(
            "INSERT INTO dbo.OrderItems (OrderId, LineNumber, ProductCode, Quantity, UnitPrice) " +
            "VALUES (@OrderId, 1, N'DUPLICATE-LINE', 1, 0);",
            command => command.Parameters.Add("@OrderId", System.Data.SqlDbType.BigInt).Value = stored.Id,
            2627,
            "UQ_OrderItems_OrderId_LineNumber");
    }

    [SqlServerFact]
    public async Task Store_returns_the_original_complete_snapshot_for_an_existing_external_id()
    {
        var externalId = NewExternalId();
        var original = CreateOrder(
            externalId,
            "Original winner",
            10m,
            ValidatedOrderItem.Create(1, "ORIGINAL", 1, 10m));
        var changed = CreateOrder(
            externalId,
            "Changed source",
            20m,
            ValidatedOrderItem.Create(1, "CHANGED", 2, 10m));

        var created = await Repository.StoreIfAbsentAsync(original, CancellationToken.None);
        var duplicate = await Repository.StoreIfAbsentAsync(changed, CancellationToken.None);

        Assert.Equal(StoreOrderStatus.Created, created.Status);
        Assert.Equal(StoreOrderStatus.AlreadyExists, duplicate.Status);
        AssertSnapshotEquals(created.Snapshot, duplicate.Snapshot);
        Assert.Equal("Original winner", duplicate.Snapshot.CustomerName);
        Assert.Equal("ORIGINAL", Assert.Single(duplicate.Snapshot.Items).ProductCode);
    }

    [SqlServerFact]
    public async Task Concurrent_same_id_imports_return_one_created_and_one_complete_winner()
    {
        var externalId = NewExternalId();
        var winnerCandidate = CreateOrder(
            externalId,
            "Concurrent A",
            12m,
            ValidatedOrderItem.Create(1, "A-1", 1, 5m),
            ValidatedOrderItem.Create(2, "A-2", 1, 7m));
        var otherCandidate = CreateOrder(
            externalId,
            "Concurrent B",
            12m,
            ValidatedOrderItem.Create(1, "B-1", 1, 6m),
            ValidatedOrderItem.Create(2, "B-2", 1, 6m));
        var firstRepository = new SqlOrderRepository(fixture.RequiredRuntimeConnectionString);
        var secondRepository = new SqlOrderRepository(fixture.RequiredRuntimeConnectionString);

        Assert.Null(await firstRepository.FindByExternalIdAsync(winnerCandidate.ExternalId, CancellationToken.None));
        Assert.Null(await secondRepository.FindByExternalIdAsync(winnerCandidate.ExternalId, CancellationToken.None));

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstTask = Task.Run(async () =>
        {
            await start.Task;
            return await firstRepository.StoreIfAbsentAsync(winnerCandidate, CancellationToken.None);
        });
        var secondTask = Task.Run(async () =>
        {
            await start.Task;
            return await secondRepository.StoreIfAbsentAsync(otherCandidate, CancellationToken.None);
        });
        start.SetResult();

        var results = await Task.WhenAll(firstTask, secondTask);
        Assert.Single(results, result => result.Status == StoreOrderStatus.Created);
        Assert.Single(results, result => result.Status == StoreOrderStatus.AlreadyExists);
        Assert.Equal(results[0].Snapshot.Id, results[1].Snapshot.Id);
        Assert.Equal(results[0].Snapshot.ExternalId, results[1].Snapshot.ExternalId);
        Assert.Equal(2, results[0].Snapshot.Items.Count);
        Assert.Equal(results[0].Snapshot.Items.Select(item => item.LineNumber),
            results[1].Snapshot.Items.Select(item => item.LineNumber));
    }

    [SqlServerFact]
    public async Task Non_external_id_constraint_failure_is_integrity_violation_and_rolls_back_all_rows()
    {
        var externalId = NewExternalId();
        var triggerName = "TR_EIGTest_RejectLine2_" + Guid.NewGuid().ToString("N");
        await ExecuteProvisionerCommandAsync($"""
            CREATE TRIGGER dbo.[{triggerName}]
            ON dbo.OrderItems
            WITH EXECUTE AS OWNER
            AFTER INSERT
            AS
            BEGIN
                SET NOCOUNT ON;
                UPDATE target
                SET Quantity = 0
                FROM dbo.OrderItems AS target
                INNER JOIN inserted AS source ON source.Id = target.Id
                WHERE source.LineNumber = 2;
            END;
            """);

        try
        {
            var order = CreateOrder(
                externalId,
                "Rollback test",
                3m,
                ValidatedOrderItem.Create(1, "VALID-LINE", 1, 1m),
                ValidatedOrderItem.Create(2, "FAIL-LINE", 1, 2m));

            var failure = await Assert.ThrowsAsync<OrderPersistenceException>(() =>
                Repository.StoreIfAbsentAsync(order, CancellationToken.None));

            Assert.Equal(OrderPersistenceFailureKind.IntegrityViolation, failure.Kind);
            Assert.Null(await Repository.FindByExternalIdAsync(order.ExternalId, CancellationToken.None));
            Assert.Equal(0L, await CountItemsForExternalIdAsync(externalId));
        }
        finally
        {
            await ExecuteProvisionerCommandAsync($"DROP TRIGGER dbo.[{triggerName}];");
        }
    }

    [SqlServerFact]
    public async Task Commit_acknowledgement_loss_reconciles_to_complete_persisted_winner()
    {
        var order = CreateOrder(
            NewExternalId(),
            "Commit reconciliation",
            4m,
            ValidatedOrderItem.Create(1, "COMMIT-1", 1, 4m));
        var repository = new SqlOrderRepository(
            fixture.RequiredRuntimeConnectionString,
            async (transaction, cancellationToken) =>
            {
                await transaction.CommitAsync(cancellationToken);
                throw new IOException("Simulated lost commit acknowledgement.");
            });

        var result = await repository.StoreIfAbsentAsync(order, CancellationToken.None);

        Assert.Equal(StoreOrderStatus.AlreadyExists, result.Status);
        Assert.Equal(order.ExternalId, result.Snapshot.ExternalId);
        Assert.Equal(order.TotalAmount, result.Snapshot.TotalAmount);
        Assert.Single(result.Snapshot.Items);
    }

    [SqlServerFact]
    public async Task Sql_command_timeout_is_unavailable_and_rolls_back_the_order()
    {
        var externalId = NewExternalId();
        var triggerName = "TR_EIGTest_DelayForTimeout_" + Guid.NewGuid().ToString("N");
        await ExecuteProvisionerCommandAsync($"""
            CREATE TRIGGER dbo.[{triggerName}]
            ON dbo.OrderItems
            AFTER INSERT
            AS
            BEGIN
                SET NOCOUNT ON;
                WAITFOR DELAY '00:00:07';
            END;
            """);

        try
        {
            var order = CreateOrder(
                externalId,
                "SQL timeout",
                1m,
                ValidatedOrderItem.Create(1, "TIMEOUT-1", 1, 1m));

            var failure = await Assert.ThrowsAsync<OrderPersistenceException>(() =>
                Repository.StoreIfAbsentAsync(order, CancellationToken.None));

            Assert.Equal(OrderPersistenceFailureKind.Unavailable, failure.Kind);
            Assert.Null(await Repository.FindByExternalIdAsync(order.ExternalId, CancellationToken.None));
        }
        finally
        {
            await ExecuteProvisionerCommandAsync($"DROP TRIGGER dbo.[{triggerName}];");
        }
    }

    [SqlServerFact]
    public async Task Caller_cancellation_during_sql_command_propagates_and_rolls_back_the_order()
    {
        var externalId = NewExternalId();
        var triggerName = "TR_EIGTest_DelayForCancellation_" + Guid.NewGuid().ToString("N");
        await ExecuteProvisionerCommandAsync($"""
            CREATE TRIGGER dbo.[{triggerName}]
            ON dbo.OrderItems
            AFTER INSERT
            AS
            BEGIN
                SET NOCOUNT ON;
                WAITFOR DELAY '00:00:07';
            END;
            """);

        try
        {
            var order = CreateOrder(
                externalId,
                "Caller cancellation",
                1m,
                ValidatedOrderItem.Create(1, "CANCEL-1", 1, 1m));
            using var cancellation = new CancellationTokenSource();
            var storeTask = Repository.StoreIfAbsentAsync(order, cancellation.Token);

            await Task.Delay(TimeSpan.FromMilliseconds(300));
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storeTask);
            Assert.Null(await Repository.FindByExternalIdAsync(order.ExternalId, CancellationToken.None));
        }
        finally
        {
            await ExecuteProvisionerCommandAsync($"DROP TRIGGER dbo.[{triggerName}];");
        }
    }

    [SqlServerFact]
    public async Task Read_list_orders_tied_import_times_by_id_descending_and_pages_consistently()
    {
        var stored = new List<OrderSnapshot>();
        for (var index = 1; index <= 3; index++)
        {
            var order = CreateOrder(
                NewExternalId(),
                $"Page order {index}",
                1m,
                ValidatedOrderItem.Create(1, $"PAGE-{index}", 1, 1m));
            stored.Add((await Repository.StoreIfAbsentAsync(order, CancellationToken.None)).Snapshot);
        }

        await SetImportedAtAsync(stored.Select(snapshot => snapshot.Id),
            new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var pageOne = await Repository.ListAsync(OrderListQuery.Create(page: 1, pageSize: 2), CancellationToken.None);
        var pageTwo = await Repository.ListAsync(OrderListQuery.Create(page: 2, pageSize: 2), CancellationToken.None);
        var expectedIds = stored.Select(snapshot => snapshot.Id).OrderByDescending(id => id).ToArray();

        Assert.True(pageOne.TotalCount >= 3);
        Assert.Equal(pageOne.TotalCount, pageTwo.TotalCount);
        Assert.Equal(expectedIds.Take(2), pageOne.Items.Select(item => item.Id));
        Assert.Equal(expectedIds[2], pageTwo.Items[0].Id);
    }

    private async Task ExecuteProvisionerCommandAsync(string commandText)
    {
        await using var connection = new SqlConnection(fixture.RequiredProvisionerConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(commandText, connection) { CommandTimeout = 5 };
        await command.ExecuteNonQueryAsync();
    }

    private async Task AssertConstraintErrorAsync(
        string commandText,
        Action<SqlCommand> configure,
        int expectedNumber,
        string expectedConstraintName)
    {
        await using var connection = new SqlConnection(fixture.RequiredProvisionerConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(commandText, connection) { CommandTimeout = 5 };
        configure(command);

        var exception = await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(expectedNumber, exception.Number);
        Assert.Contains(expectedConstraintName, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<long> CountItemsForExternalIdAsync(string externalId)
    {
        await using var connection = new SqlConnection(fixture.RequiredRuntimeConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(
            "SELECT COUNT_BIG(*) FROM dbo.OrderItems AS i INNER JOIN dbo.Orders AS o ON o.Id = i.OrderId WHERE o.ExternalId = @ExternalId;",
            connection)
        {
            CommandTimeout = 5
        };
        command.Parameters.Add("@ExternalId", System.Data.SqlDbType.NVarChar, 50).Value = externalId;
        return (long)(await command.ExecuteScalarAsync() ?? 0L);
    }

    private async Task SetImportedAtAsync(IEnumerable<long> ids, DateTime importedAt)
    {
        await using var connection = new SqlConnection(fixture.RequiredProvisionerConnectionString);
        await connection.OpenAsync();
        foreach (var id in ids)
        {
            await using var command = new SqlCommand(
                "UPDATE dbo.Orders SET ImportedAt = @ImportedAt WHERE Id = @Id;",
                connection)
            {
                CommandTimeout = 5
            };
            var date = command.Parameters.Add("@ImportedAt", System.Data.SqlDbType.DateTime2);
            date.Scale = 3;
            date.Value = importedAt;
            command.Parameters.Add("@Id", System.Data.SqlDbType.BigInt).Value = id;
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }
    }

    private static ValidatedOrder CreateOrder(
        string externalId,
        string customerName,
        decimal totalAmount,
        params ValidatedOrderItem[] items) =>
        ValidatedOrder.Create(
            ExternalOrderId.Create(externalId),
            customerName,
            new DateTimeOffset(2026, 12, 27, 14, 30, 0, TimeSpan.Zero),
            totalAmount,
            items);

    private static string NewExternalId() => "EIGTEST-" + Guid.NewGuid().ToString("N").ToUpperInvariant();

    private static void AssertSnapshotEquals(OrderSnapshot expected, OrderSnapshot? actual)
    {
        Assert.NotNull(actual);
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.ExternalId, actual.ExternalId);
        Assert.Equal(expected.CustomerName, actual.CustomerName);
        Assert.Equal(expected.OrderDate, actual.OrderDate);
        Assert.Equal(expected.TotalAmount, actual.TotalAmount);
        Assert.Equal(expected.ImportedAt, actual.ImportedAt);
        Assert.Equal(expected.Items, actual.Items);
    }
}
