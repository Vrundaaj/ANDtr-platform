// FILE: Notification.cs (DATABASE TABLE). A message for a user about a review.
namespace ANDtr.Web.Models;

public class Notification
{
    // Unique number (primary key).
    public int Id { get; set; }

    // Who receives it.
    public string UserId { get; set; } = string.Empty;

    // Which review it is about.
    public int RiskReviewId { get; set; }

    // The text.
    public string Message { get; set; } = string.Empty;

    // When it was made.
    public DateTime CreatedAt { get; set; }

    // Has the user read it?
    public bool IsRead { get; set; }

    // Links to the user and the review.
    public ApplicationUser? User { get; set; }

    public RiskReview? RiskReview { get; set; }
}
