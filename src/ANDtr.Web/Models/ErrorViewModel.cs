// FILE: ErrorViewModel.cs (PAGE DATA). Data for the error page.
namespace ANDtr.Web.Models;

public class ErrorViewModel
{
    // An ID that helps find the error in the log.
    public string? RequestId { get; set; }

    // Show the ID only if there is one.
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
