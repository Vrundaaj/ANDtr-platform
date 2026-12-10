// FILE: ReviewReassignmentViewModel.cs (PAGE DATA). Data for the "Reviews owned by" page (A6). Not a database table.
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ANDtr.Web.Models;

public class ReviewReassignmentViewModel
{
    // The user whose reviews are shown.
    public string UserId { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    // False when the user is deactivated: the usual reason to reassign their reviews.
    public bool IsActive { get; set; }

    // The reviews this user owns.
    public List<OwnedReviewItem> Reviews { get; set; } = [];

    // Active employees who can take over.
    public List<SelectListItem> EmployeeOptions { get; set; } = [];
}

// One row in the reviews table.
public class OwnedReviewItem
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    // The organisation it is shared with, or null if it is not shared yet.
    public string? OrganisationName { get; set; }

    public int NoticeCount { get; set; }

    public DateTime CreatedAt { get; set; }
}
