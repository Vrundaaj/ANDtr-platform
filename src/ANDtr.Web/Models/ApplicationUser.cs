// FILE: ApplicationUser.cs (DATABASE TABLE). A user. Email and password hash come from IdentityUser.
using Microsoft.AspNetCore.Identity;

namespace ANDtr.Web.Models;

public class ApplicationUser : IdentityUser
{
    // The user's name.
    public string FullName { get; set; } = string.Empty;

    // Which organisation they belong to. Empty for staff.
    public int? OrganisationId { get; set; }

    // False means deactivated: cannot log in.
    public bool IsActive { get; set; } = true;

    // When the account was made.
    public DateTime CreatedAt { get; set; }

    // Last login. Empty means never.
    public DateTime? LastLoginAt { get; set; }

    // Last time the user opened a page ("last seen", saved by LastSeenMiddleware).
    public DateTime? LastSeenAt { get; set; }

    // True while signed in; Logout sets it to false. Shown as "Online" on the admin pages.
    public bool IsOnline { get; set; }

    // Set when an admin deletes the account: it is hidden from the users list but kept, with its history.
    public DateTime? DeletedAt { get; set; }

    // Link to the organisation itself.
    public CustomerOrganisation? Organisation { get; set; }
}
