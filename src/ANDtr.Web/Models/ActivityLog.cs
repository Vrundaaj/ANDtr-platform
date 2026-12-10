// FILE: ActivityLog.cs (DATABASE TABLE). A record of something a user did. Its page is not built yet.
namespace ANDtr.Web.Models;

public class ActivityLog
{
    // Unique number (primary key).
    public int Id { get; set; }

    // Who did it.
    public string UserId { get; set; } = string.Empty;

    // What they did.
    public string Action { get; set; } = string.Empty;

    // The review involved, if any.
    public int? RiskReviewId { get; set; }

    // When it happened.
    public DateTime CreatedAt { get; set; }

    // Links to the user and the review.
    public ApplicationUser? User { get; set; }

    public RiskReview? RiskReview { get; set; }
}
