namespace Gateway.Application.Orders;

public sealed class OrderListQuery
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;

    private OrderListQuery(int page, int pageSize)
    {
        Page = page;
        PageSize = pageSize;
        Offset = ((long)page - 1) * pageSize;
    }

    public int Page { get; }

    public int PageSize { get; }

    public long Offset { get; }

    public static OrderListQuery Create(
        int page = DefaultPage,
        int pageSize = DefaultPageSize)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be at least 1.");
        }

        if (pageSize < 1 || pageSize > MaximumPageSize)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pageSize),
                $"Page size must be between 1 and {MaximumPageSize}.");
        }

        return new OrderListQuery(page, pageSize);
    }
}

public sealed class OrderPage
{
    public OrderPage(OrderListQuery query, IEnumerable<OrderSummary> items, long totalCount)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(items);

        if (totalCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalCount));
        }

        var snapshot = items.ToArray();
        if (snapshot.Length > query.PageSize)
        {
            throw new ArgumentException("A page cannot contain more than its page size.", nameof(items));
        }

        Page = query.Page;
        PageSize = query.PageSize;
        TotalCount = totalCount;
        Items = Array.AsReadOnly(snapshot);
    }

    public int Page { get; }

    public int PageSize { get; }

    public long TotalCount { get; }

    public IReadOnlyList<OrderSummary> Items { get; }
}
