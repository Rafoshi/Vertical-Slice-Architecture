namespace AuthService.Application.Common;

/// <summary>
/// Railway-oriented Result type for explicit error handling without exceptions.
///
/// WHY: Exceptions should be exceptional (unexpected, unrecoverable).
/// For expected business failures (bad password, duplicate email), use Result
/// so the caller is FORCED by the compiler to handle both success and failure paths.
///
/// Usage:
///   Result&lt;Guid, string&gt; result = await handler.Handle(cmd, ct);
///   return result.Match(
///       onSuccess: id => Ok(id),
///       onError:   err => BadRequest(err)
///   );
/// </summary>
public readonly struct Result<TValue, TError>
{
    public TValue? Value { get; }
    public TError? Error { get; }
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;

    private Result(TValue value) { Value = value; IsSuccess = true; Error = default; }
    private Result(TError error) { Error = error; IsSuccess = false; Value = default; }

    /// <summary>Implicitly wrap a value in a successful Result.</summary>
    public static implicit operator Result<TValue, TError>(TValue value) => new(value);

    /// <summary>Implicitly wrap an error in a failed Result.</summary>
    public static implicit operator Result<TValue, TError>(TError error) => new(error);

    /// <summary>
    /// Pattern-match on success/failure — forces callers to handle both paths.
    /// </summary>
    public TResult Match<TResult>(
        Func<TValue, TResult> onSuccess,
        Func<TError, TResult> onError)
        => IsSuccess ? onSuccess(Value!) : onError(Error!);

    /// <summary>Execute side effects without returning a value.</summary>
    public void Switch(Action<TValue> onSuccess, Action<TError> onError)
    {
        if (IsSuccess) onSuccess(Value!);
        else onError(Error!);
    }

    public override string ToString()
        => IsSuccess ? $"Success({Value})" : $"Failure({Error})";
}
