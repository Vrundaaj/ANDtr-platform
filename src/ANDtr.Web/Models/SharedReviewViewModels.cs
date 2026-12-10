// FILE: SharedReviewViewModels.cs (PAGE DATA). What a customer is allowed to see of a review.
namespace ANDtr.Web.Models;

// Customer portal pages (A2-05): what a customer sees of reviews shared with their organisation.
// Data for the customer home page.
public class SharedReviewsHomeViewModel
{
    public string? OrganisationName { get; set; }

    public List<SharedReviewListItem> Reviews { get; set; } = [];
}

// One row in the list of reviews.
public class SharedReviewListItem
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string SharedBy { get; set; } = string.Empty;

    public DateTime SharedAt { get; set; }

    public int NoticeCount { get; set; }

    public int CommentCount { get; set; }
}

// Data for the page that shows one review.
public class SharedReviewDetails
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string OrganisationName { get; set; } = string.Empty;

    public string SharedBy { get; set; } = string.Empty;

    public DateTime SharedAt { get; set; }

    public List<SharedNoticeItem> Notices { get; set; } = [];

    // Internal comments are never included.
    public List<SharedCommentItem> Comments { get; set; } = [];
}

// One recall notice on that page.
public class SharedNoticeItem
{
    public string RecallNumber { get; set; } = string.Empty;

    public string ProductCodeName { get; set; } = string.Empty;

    public string ProductDescription { get; set; } = string.Empty;

    public string FirmName { get; set; } = string.Empty;

    public int RecallClass { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string WebAddress { get; set; } = string.Empty;
}

// One comment on that page.
public class SharedCommentItem
{
    public string Author { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}
