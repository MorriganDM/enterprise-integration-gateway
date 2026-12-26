namespace Gateway.Application;

public enum LegacyOrderFailureKind
{
    InvalidResponse,
    UnexpectedFault,
    Unavailable,
    Timeout
}

public sealed class LegacyOrderReadException : Exception
{
    public LegacyOrderReadException(
        LegacyOrderFailureKind kind,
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

    public LegacyOrderFailureKind Kind { get; }
}
