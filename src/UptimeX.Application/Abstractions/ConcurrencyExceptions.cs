namespace UptimeX.Application.Abstractions;

public sealed class ConcurrencyConflictException(Exception? inner = null)
    : Exception("Conflito de concorrência ao salvar.", inner);

public sealed class UniqueConstraintViolationException(string? constraintName, Exception? inner = null)
    : Exception("Violação de unicidade ao salvar.", inner)
{
    public string? ConstraintName { get; } = constraintName;
}
