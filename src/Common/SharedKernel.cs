using System.Text.RegularExpressions;

namespace AuthService.Common;

/// <summary>
/// Railway-oriented Result monad — shared across all feature slices.
/// Forces the caller to handle both success and failure paths at compile time.
/// </summary>
public readonly struct Result<TValue, TError>
{
    public TValue? Value { get; }
    public TError? Error { get; }
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;

    private Result(TValue value) { Value = value; IsSuccess = true; }
    private Result(TError error) { Error = error; IsSuccess = false; }

    public static implicit operator Result<TValue, TError>(TValue value) => new(value);
    public static implicit operator Result<TValue, TError>(TError error) => new(error);

    public TResult Match<TResult>(Func<TValue, TResult> onSuccess, Func<TError, TResult> onError)
        => IsSuccess ? onSuccess(Value!) : onError(Error!);

    public void Switch(Action<TValue> onSuccess, Action<TError> onError)
    { if (IsSuccess) onSuccess(Value!); else onError(Error!); }

    public override string ToString()
        => IsSuccess ? $"Ok({Value})" : $"Err({Error})";
}

/// <summary>
/// Strongly-typed email value object. Shared across slices as a primitive wrapper.
/// </summary>
public sealed record Email
{
    private static readonly Regex EmailRegex =
        new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string Value { get; }
    private Email(string value) => Value = value;

    public static Result<Email, string> Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Email cannot be empty.";
        if (!EmailRegex.IsMatch(raw)) return "Invalid email format.";
        if (raw.Length > 254) return "Email cannot exceed 254 characters.";
        return new Email(raw.Trim().ToLowerInvariant());
    }

    public static implicit operator string(Email email) => email.Value;
    public override string ToString() => Value;
}

/// <summary>
/// Strongly-typed BCrypt hash wrapper. Prevents confusing a plain string with a hash.
/// </summary>
public sealed record HashedPassword
{
    public string Value { get; }
    internal HashedPassword(string hash) => Value = hash;
    public static implicit operator string(HashedPassword p) => p.Value;
}
