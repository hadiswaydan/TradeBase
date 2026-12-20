namespace TradeBase.SharedKernel.Results;

/// <summary>
/// The outcome of an operation that can fail for an expected business reason (F1).
/// Either a success, or a failure carrying exactly one <see cref="Results.Error"/>.
/// </summary>
public class Result
{
    private readonly Error? _error;

    protected Result(Error? error)
    {
        _error = error;
    }

    public bool IsSuccess => _error is null;

    public bool IsFailure => !IsSuccess;

    /// <summary>
    /// The failure reason. Reading it on a success is a programming error, so it throws
    /// instead of returning null: callers must check <see cref="IsFailure"/> first.
    /// </summary>
    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => new(null);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result(error);
    }

    /// <summary>Lets a method returning <see cref="Result"/> write <c>return SomeErrors.X;</c>.</summary>
    public static implicit operator Result(Error error) => Failure(error);
}

/// <summary>
/// The outcome of an operation that produces a value on success.
/// </summary>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T value)
        : base(null)
    {
        _value = value;
    }

    private Result(Error error)
        : base(error)
    {
    }

    /// <summary>The value. Reading it on a failure throws: callers must check <see cref="Result.IsSuccess"/> first.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    public static Result<T> Success(T value) => new(value);

    public static new Result<T> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(error);
    }

    /// <summary>Lets a method returning <c>Result&lt;T&gt;</c> write <c>return value;</c>.</summary>
    public static implicit operator Result<T>(T value) => Success(value);

    /// <summary>Lets a method returning <c>Result&lt;T&gt;</c> write <c>return SomeErrors.X;</c>.</summary>
    public static implicit operator Result<T>(Error error) => Failure(error);
}
