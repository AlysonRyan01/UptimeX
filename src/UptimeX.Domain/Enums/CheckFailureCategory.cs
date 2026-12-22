namespace UptimeX.Domain.Enums;

public enum CheckFailureCategory
{
    UnexpectedStatusCode,
    Timeout,
    ConnectionFailed,
    DnsFailure,
    TlsFailure,
    BlockedDestination,
    InternalError
}
