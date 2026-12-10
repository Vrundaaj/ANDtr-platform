// FILE: OrganisationListItem.cs (PAGE DATA). One row in the organisations list.
namespace ANDtr.Web.Models;

public class OrganisationListItem
{
    // Which organisation.
    public int Id { get; set; }

    // Name and contact email shown in the row.
    public string Name { get; set; } = string.Empty;

    public string ContactEmail { get; set; } = string.Empty;

    // How many users, and how many shared reviews.
    public int UserCount { get; set; }

    public int SharedReviewCount { get; set; }

    // When it was added.
    public DateTime CreatedAt { get; set; }
}
