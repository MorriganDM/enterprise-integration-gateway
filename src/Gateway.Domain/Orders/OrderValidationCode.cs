namespace Gateway.Domain.Orders;

public enum OrderValidationCode
{
    InvalidCustomerName,
    InvalidOrderDate,
    InvalidTotalAmount,
    MissingItems,
    InvalidLineNumber,
    InvalidProductCode,
    InvalidQuantity,
    InvalidUnitPrice,
    TotalAmountMismatch,
    MonetaryOverflow
}
