// M03 foundation: explicit success/failure without exceptions for expected failures.

using System.Diagnostics.CodeAnalysis;

namespace DentalLab.Domain.Common;

/// <summary>Result of an operation that can fail in an expected way. No exceptions for control flow.</summary>
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T value) { IsSuccess = true; _value = value; Error = null; }
    private Result(Error error) { IsSuccess = false; _value = default; Error = error; }

    [MemberNotNullWhen(true, nameof(_value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess { get; }
    public Error? Error { get; }

    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailure => !IsSuccess;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException($"No value present. Error: {Error}");

    public static Result<T> Ok(T value) =>
        value is null ? throw new ArgumentNullException(nameof(value)) : new Result<T>(value);

    /// <summary>Success that deliberately carries no value. Only meaningful when T is a
    /// nullable reference type — used by optional lookups (e.g. "no branch selected")
    /// so the absence of a value is a success, not an exception.</summary>
    public static Result<T> OkOrNull(T? value) => new Result<T>(value!);

    public static Result<T> Fail(Error error) =>
        error is null ? throw new ArgumentNullException(nameof(error)) : new Result<T>(error);
}

/// <summary>Non-generic result for operations without a return value.</summary>
public sealed class Result
{
    private Result(bool isSuccess, Error? error) { IsSuccess = isSuccess; Error = error; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess { get; }
    public Error? Error { get; }

    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailure => !IsSuccess;

    public static Result Ok() => new(true, null);
    public static Result Fail(Error error) =>
        error is null ? throw new ArgumentNullException(nameof(error)) : new(false, error);
}
