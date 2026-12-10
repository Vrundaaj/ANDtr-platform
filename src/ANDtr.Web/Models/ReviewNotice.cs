// FILE: ReviewNotice.cs (DATABASE TABLE). Links reviews and notices: a review has many notices, and a notice can be in many reviews.
namespace ANDtr.Web.Models;

public class ReviewNotice
{
    // Unique number (primary key).
    public int Id { get; set; }

    // Which review.
    public int RiskReviewId { get; set; }

    // Which notice.
    public int NoticeId { get; set; }

    // When it was added.
    public DateTime AddedAt { get; set; }

    // Links to the review and the notice.
    public RiskReview? RiskReview { get; set; }

    public Notice? Notice { get; set; }

    // Comments about this notice in this review.
    public ICollection<Comment> Comments { get; set; } = [];
}
