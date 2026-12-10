// FILE: Comment.cs (DATABASE TABLE). A comment on a review.
namespace ANDtr.Web.Models;

public class Comment
{
    // Unique number (primary key).
    public int Id { get; set; }

    // The review it belongs to.
    public int RiskReviewId { get; set; }

    // The notice it is about. Empty means it is about the whole review.
    public int? ReviewNoticeId { get; set; }

    // Who wrote it.
    public string AuthorId { get; set; } = string.Empty;

    // The text.
    public string Body { get; set; } = string.Empty;

    // True means staff only: customers never see it.
    public bool IsInternal { get; set; }

    // When it was written.
    public DateTime CreatedAt { get; set; }

    // Links to the review, notice and author.
    public RiskReview? RiskReview { get; set; }

    public ReviewNotice? ReviewNotice { get; set; }

    public ApplicationUser? Author { get; set; }
}
