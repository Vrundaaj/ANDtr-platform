// FILE: CustomerOrganisation.cs (DATABASE TABLE). A customer organisation, for example a hospital group.
namespace ANDtr.Web.Models;

public class CustomerOrganisation
{
    // Unique number (primary key).
    public int Id { get; set; }

    // Organisation name. Must be unique.
    public string Name { get; set; } = string.Empty;

    // Who to contact.
    public string ContactEmail { get; set; } = string.Empty;

    // Optional notes.
    public string? Notes { get; set; }

    // When it was added.
    public DateTime CreatedAt { get; set; }

    // The customers in this organisation.
    public ICollection<ApplicationUser> Users { get; set; } = [];

    // The reviews linked to this organisation.
    public ICollection<RiskReview> RiskReviews { get; set; } = [];
}
