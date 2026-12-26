namespace Gateway.Application;

public enum OrderPersistenceFailureKind
{
    Unavailable,
    CommitOutcomeUnknown,
    IntegrityViolation,
    Unexpected
}

public sealed class OrderPersistenceException : Exception
{
    public OrderPersistenceException(
        OrderPersistenceFailureKind kind,
        string message,
        Exception? innerException = null)
        : base(message, innerException)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        Kind = kind;
    }

    public OrderPersistenceFailureKind Kind { get; }
}
