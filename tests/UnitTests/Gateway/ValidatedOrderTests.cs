using Gateway.Domain.Orders;
using Xunit;

namespace Gateway.UnitTests;

public sealed class ValidatedOrderTests
{
    private static readonly ExternalOrderId ExternalId = ExternalOrderId.Create("SO-1001");
    private static readonly DateTimeOffset UtcOrderDate =
        new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_accepts_valid_order_and_preserves_contiguous_line_order()
    {
        var firstItem = ValidatedOrderItem.Create(1, "PROD-01", 2, 30.25000m);
        var secondItem = ValidatedOrderItem.Create(2, "PROD-02", 1, 65.00m);

        var order = ValidatedOrder.Create(
            ExternalId,
            "Example Retail Ltd",
            UtcOrderDate,
            125.50m,
            [firstItem, secondItem]);

        Assert.Equal(ExternalId, order.ExternalId);
        Assert.Equal("Example Retail Ltd", order.CustomerName);
        Assert.Equal(UtcOrderDate, order.OrderDate);
        Assert.Equal(125.50m, order.TotalAmount);
        Assert.Equal(new byte[] { 1, 2 }, order.Items.Select(item => item.LineNumber).ToArray());
        Assert.Equal(new[] { "PROD-01", "PROD-02" }, order.Items.Select(item => item.ProductCode));
        Assert.Equal(30.25m, order.Items[0].UnitPrice);
    }

    [Fact]
    public void Create_preserves_nonblank_customer_name_value()
    {
        var customerName = "  Example Retail Ltd  ";
        var item = ValidatedOrderItem.Create(1, "PROD-01", 1, 10m);

        var order = ValidatedOrder.Create(
            ExternalId,
            customerName,
            UtcOrderDate,
            10m,
            [item]);

        Assert.Equal(customerName, order.CustomerName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_rejects_empty_customer_name(string? customerName)
    {
        var item = ValidatedOrderItem.Create(1, "PROD-01", 1, 10m);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(ExternalId, customerName, UtcOrderDate, 10m, [item]));

        Assert.Equal(OrderValidationCode.InvalidCustomerName, exception.Code);
    }

    [Fact]
    public void Create_rejects_customer_name_longer_than_200_utf16_code_units()
    {
        var item = ValidatedOrderItem.Create(1, "PROD-01", 1, 10m);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(ExternalId, new string('A', 201), UtcOrderDate, 10m, [item]));

        Assert.Equal(OrderValidationCode.InvalidCustomerName, exception.Code);
    }

    [Theory]
    [MemberData(nameof(InvalidDates))]
    public void Create_rejects_non_utc_or_sub_millisecond_order_dates(DateTimeOffset orderDate)
    {
        var item = ValidatedOrderItem.Create(1, "PROD-01", 1, 10m);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(ExternalId, "Example Retail Ltd", orderDate, 10m, [item]));

        Assert.Equal(OrderValidationCode.InvalidOrderDate, exception.Code);
    }

    public static IEnumerable<object[]> InvalidDates()
    {
        yield return new object[]
        {
            new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.FromHours(1))
        };
        yield return new object[] { UtcOrderDate.AddTicks(1) };
    }

    [Theory]
    [MemberData(nameof(InvalidItems))]
    public void Item_create_rejects_invalid_item_values(
        int lineNumber,
        string productCode,
        int quantity,
        decimal unitPrice,
        OrderValidationCode expectedCode)
    {
        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrderItem.Create(lineNumber, productCode, quantity, unitPrice));

        Assert.Equal(expectedCode, exception.Code);
    }

    public static IEnumerable<object[]> InvalidItems()
    {
        yield return new object[] { 0, "PROD-01", 1, 10m, OrderValidationCode.InvalidLineNumber };
        yield return new object[] { 101, "PROD-01", 1, 10m, OrderValidationCode.InvalidLineNumber };
        yield return new object[] { 1, " ", 1, 10m, OrderValidationCode.InvalidProductCode };
        yield return new object[] { 1, "PROD-01", 0, 10m, OrderValidationCode.InvalidQuantity };
        yield return new object[] { 1, "PROD-01", 1, -0.01m, OrderValidationCode.InvalidUnitPrice };
        yield return new object[] { 1, "PROD-01", 1, 10.00001m, OrderValidationCode.InvalidUnitPrice };
    }

    [Fact]
    public void Item_create_rejects_product_code_longer_than_50_utf16_code_units()
    {
        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrderItem.Create(1, new string('P', 51), 1, 1m));

        Assert.Equal(OrderValidationCode.InvalidProductCode, exception.Code);
    }

    [Fact]
    public void Create_rejects_missing_or_empty_items()
    {
        var missingItems = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(ExternalId, "Example Retail Ltd", UtcOrderDate, 0m, null));
        var emptyItems = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(
                ExternalId,
                "Example Retail Ltd",
                UtcOrderDate,
                0m,
                Array.Empty<ValidatedOrderItem>()));

        Assert.Equal(OrderValidationCode.MissingItems, missingItems.Code);
        Assert.Equal(OrderValidationCode.MissingItems, emptyItems.Code);
    }

    [Fact]
    public void Create_rejects_noncontiguous_or_out_of_order_line_numbers()
    {
        var firstItem = ValidatedOrderItem.Create(1, "PROD-01", 1, 10m);
        var thirdItem = ValidatedOrderItem.Create(3, "PROD-03", 1, 20m);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(
                ExternalId,
                "Example Retail Ltd",
                UtcOrderDate,
                30m,
                [firstItem, thirdItem]));

        Assert.Equal(OrderValidationCode.InvalidLineNumber, exception.Code);
    }

    [Fact]
    public void Create_rejects_mismatched_total()
    {
        var item = ValidatedOrderItem.Create(1, "PROD-01", 2, 30.25m);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(
                ExternalId,
                "Example Retail Ltd",
                UtcOrderDate,
                60.49m,
                [item]));

        Assert.Equal(OrderValidationCode.TotalAmountMismatch, exception.Code);
    }

    [Fact]
    public void Create_accepts_decimal_19_4_upper_bound()
    {
        const decimal maximum = 999999999999999.9999m;
        var item = ValidatedOrderItem.Create(1, "PROD-01", 1, maximum);

        var order = ValidatedOrder.Create(
            ExternalId,
            "Example Retail Ltd",
            UtcOrderDate,
            maximum,
            [item]);

        Assert.Equal(maximum, order.TotalAmount);
    }

    [Fact]
    public void Item_create_rejects_amount_above_decimal_19_4_upper_bound()
    {
        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrderItem.Create(1, "PROD-01", 1, 1000000000000000m));

        Assert.Equal(OrderValidationCode.InvalidUnitPrice, exception.Code);
    }

    [Fact]
    public void Create_rejects_total_with_nonzero_precision_beyond_four_places()
    {
        var item = ValidatedOrderItem.Create(1, "PROD-01", 1, 10.0001m);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(
                ExternalId,
                "Example Retail Ltd",
                UtcOrderDate,
                10.00011m,
                [item]));

        Assert.Equal(OrderValidationCode.InvalidTotalAmount, exception.Code);
    }

    [Fact]
    public void Create_rejects_calculated_total_above_decimal_19_4_upper_bound()
    {
        const decimal maximum = 999999999999999.9999m;
        var item = ValidatedOrderItem.Create(1, "PROD-01", 2, maximum);

        var exception = Assert.Throws<OrderValidationException>(() =>
            ValidatedOrder.Create(
                ExternalId,
                "Example Retail Ltd",
                UtcOrderDate,
                maximum,
                [item]));

        Assert.Equal(OrderValidationCode.MonetaryOverflow, exception.Code);
    }
}
