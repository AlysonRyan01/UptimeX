namespace UptimeX.Application.Abstractions;

/// <summary>Lançada pela unidade de trabalho quando outra operação alterou o mesmo registro.</summary>
public sealed class ConcurrencyConflictException(Exception? inner = null)
    : Exception("Conflito de concorrência ao salvar.", inner);

/// <summary>Lançada pela unidade de trabalho quando um índice único é violado.</summary>
public sealed class UniqueConstraintViolationException(string? constraintName, Exception? inner = null)
    : Exception("Violação de unicidade ao salvar.", inner)
{
    public string? ConstraintName { get; } = constraintName;
}
