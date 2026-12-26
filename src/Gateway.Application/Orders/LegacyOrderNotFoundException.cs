namespace Gateway.Application.Orders;

public sealed class LegacyOrderNotFoundException : Exception
{
    public LegacyOrderNotFoundException()
        : base("The requested legacy order was not found.")
    {
    }
}
