// FILE: ValidationPatterns.cs (HELPER). The email pattern shared by our forms.
namespace ANDtr.Web.Models;

public static class ValidationPatterns
{
    // Stricter than [EmailAddress]: the domain must contain a dot, so "ana@medcare" is refused.
    public const string Email = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";

    // The error shown when the email does not match.
    public const string EmailMessage = "Please enter a valid email address.";

    // Phone: digits, spaces, brackets and dashes, with an optional + at the start (e.g. +44 7700 900123).
    public const string Phone = @"^\+?[0-9 ()-]{7,20}$";

    // The error shown when the phone number does not match.
    public const string PhoneMessage = "Please enter a valid phone number, e.g. +44 7700 900123.";
}
