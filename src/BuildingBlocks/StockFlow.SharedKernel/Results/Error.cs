namespace StockFlow.SharedKernel.Results;

/// <summary>
/// An expected business failure (F1). Not an exception: the caller is expected to handle it.
/// </summary>
/// <param name="Code">Stable, machine-readable identifier, "Module.Reason". Clients may rely on it.</param>
/// <param name="Message">Human-readable explanation. May change; clients should not parse it.</param>
/// <param name="Kind">Category used to choose the HTTP status code.</param>
public sealed record Error(string Code, string Message, ErrorKind Kind)
{
    public static Error Validation(string code, string message) => new(code, message, ErrorKind.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorKind.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorKind.BusinessRule);

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorKind.Unauthorized);
}
