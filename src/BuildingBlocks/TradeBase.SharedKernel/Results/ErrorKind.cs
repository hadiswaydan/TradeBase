namespace TradeBase.SharedKernel.Results;

/// <summary>
/// The category of an <see cref="Error"/>. The API maps each kind to exactly one HTTP status
/// code, in one place (F1).
/// </summary>
public enum ErrorKind
{
    /// <summary>The input breaks a rule that can be checked without loading data. HTTP 400.</summary>
    Validation,

    /// <summary>Something the request refers to does not exist. HTTP 404.</summary>
    NotFound,

    /// <summary>The request clashes with the current state, e.g. a duplicate or a finished lifecycle. HTTP 409.</summary>
    Conflict,

    /// <summary>A business rule refuses the request given the current data, e.g. not enough stock. HTTP 422.</summary>
    BusinessRule,

    /// <summary>
    /// The caller couldn't prove who they are: wrong password, locked or suspended account. HTTP 401.
    /// Only signing in returns it; once signed in, ownership failures are <see cref="NotFound"/> (O8).
    /// </summary>
    Unauthorized,
}
