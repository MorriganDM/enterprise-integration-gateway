namespace Gateway.Domain.Orders;

public sealed class OrderValidationException : ArgumentException
{
    public OrderValidationException(OrderValidationCode code, string message, string? paramName = null)
        : base(message, paramName)
    {
        if (!Enum.IsDefined(code))
        {
            throw new ArgumentOutOfRangeException(nameof(code));
        }

        Code = code;
    }

    public OrderValidationCode Code { get; }
}
