// FILE: ServiceResult.cs (BACK END). The answer a service gives: it worked, or here are the errors.
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ANDtr.Web.Services;

// One error: which form field it belongs to, and the message.
public sealed record ServiceError(string Field, string Message);

// Outcome of a service operation. Field-level errors map straight onto the form that caused them.
public sealed class ServiceResult(IReadOnlyList<ServiceError> errors)
{
    // A ready-made "it worked" answer.
    public static readonly ServiceResult Success = new([]);

    // The list of errors. Empty means success.
    public IReadOnlyList<ServiceError> Errors { get; } = errors;

    // True when there are no errors.
    public bool Succeeded => Errors.Count == 0;

    // Shortcut to make an answer with one error.
    public static ServiceResult Fail(string field, string message) => new([new ServiceError(field, message)]);

    // Puts the errors on the form, so the user can see them.
    public void CopyTo(ModelStateDictionary modelState)
    {
        foreach (var error in Errors)
        {
            modelState.AddModelError(error.Field, error.Message);
        }
    }
}
