namespace UptimeX.Domain.Common;

public sealed record Error
{
    private static readonly IReadOnlyDictionary<string, string[]> EmptyErrors =
        new Dictionary<string, string[]>();

    public static readonly Error None = new("none", string.Empty, ErrorType.Validation);

    public Error(
        string code,
        string message,
        ErrorType type,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        Code = code;
        Message = message;
        Type = type;
        Errors = errors ?? EmptyErrors;
    }

    public string Code { get; }

    public string Message { get; }

    public ErrorType Type { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public static Error Validation(string field, string message) =>
        new(
            "validation_error",
            "Dados inválidos.",
            ErrorType.Validation,
            new Dictionary<string, string[]> { [field] = [message] });

    public static Error Validation(string message, IReadOnlyDictionary<string, string[]> errors) =>
        new("validation_error", message, ErrorType.Validation, errors);

    public static Error NotFound(string message = "O recurso solicitado não foi encontrado.") =>
        new("not_found", message, ErrorType.NotFound);

    public static Error Conflict(string code, string message = "Já existe um recurso com estes dados.") =>
        new(code, message, ErrorType.Conflict);

    public static Error Unauthorized(string code, string message) =>
        new(code, message, ErrorType.Unauthorized);
}
