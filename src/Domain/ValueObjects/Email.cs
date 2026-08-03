using System.Text.RegularExpressions;
using AuthService.Application.Common;

namespace AuthService.Domain.ValueObjects;

/// <summary>
/// Email value object — immutable, self-validating.
/// Value Objects have no identity; two Emails with the same value are equal.
/// Using record semantics gives us structural equality for free.
/// </summary>
public sealed record Email
{
    private static readonly Regex EmailRegex =
        new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string Value { get; }

    // Private constructor — only factory method can create instances
    private Email(string value) => Value = value;

    /// <summary>
    /// Validates and creates an Email. Returns a Result so callers
    /// are forced to handle the failure case without exceptions for flow control.
    /// </summary>
    public static Result<Email, string> Create(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "Email cannot be empty.";

        if (!EmailRegex.IsMatch(raw))
            return "Invalid email format.";

        if (raw.Length > 254) // RFC 5321 limit
            return "Email cannot exceed 254 characters.";

        return new Email(raw.Trim().ToLowerInvariant());
    }

    // Allow implicit conversion from Email to string for convenience
    public static implicit operator string(Email email) => email.Value;

    public override string ToString() => Value;
}
