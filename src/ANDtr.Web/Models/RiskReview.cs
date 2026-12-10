// FILE: RiskReview.cs (DATABASE TABLE). A risk review made by an employee.
namespace ANDtr.Web.Models;

public class RiskReview
{
    // Unique number (primary key).
    public int Id { get; set; }

    // Review name.
    public string Name { get; set; } = string.Empty;

    // The employee who made it.
    public string OwnerId { get; set; } = string.Empty;

    // The organisation it is shared with, if any.
    public int? OrganisationId { get; set; }

    // When it was made.
    public DateTime CreatedAt { get; set; }

    // When it was shared. Empty means not shared, so customers cannot see it.
    public DateTime? SharedAt { get; set; }

    // Links to the owner and the organisation.
    public ApplicationUser? Owner { get; set; }

    public CustomerOrganisation? Organisation { get; set; }

    // Everything that belongs to this review: notices, comments, notifications, logs.
    public ICollection<ReviewNotice> ReviewNotices { get; set; } = [];

    public ICollection<Comment> Comments { get; set; } = [];

    public ICollection<Notification> Notifications { get; set; } = [];

    public ICollection<ActivityLog> ActivityLogs { get; set; } = [];
}
