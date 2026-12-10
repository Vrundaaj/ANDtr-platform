// FILE: UserListViewModel.cs (PAGE DATA). Everything the users list page needs.
namespace ANDtr.Web.Models;

// One row in the users list.
public class UserListItem
{
    public string Id { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? Role { get; set; }

    public string? Organisation { get; set; }

    public bool IsActive { get; set; }

    public DateTime? LastLoginAt { get; set; }

    // "Last seen" (WhatsApp style): last page opened, and whether they are still signed in.
    public DateTime? LastSeenAt { get; set; }

    public bool IsOnline { get; set; }

    // Online right now: signed in and seen in the last few minutes.
    public bool IsOnlineNow => Presence.IsOnline(IsOnline, LastSeenAt);

    public DateTimeOffset? LockoutEnd { get; set; }

    // Locked by Identity after too many wrong passwords.
    public bool IsLocked => LockoutEnd > DateTimeOffset.UtcNow;

    public DateTime? DeletedAt { get; set; }

    // True if an admin deleted this user.
    public bool IsDeleted => DeletedAt is not null;
}

// Users list page: the current filters and sort plus one page of results (A1, A3).
public class UserListViewModel
{
    // What was typed in the search box.
    public string? Search { get; set; }

    // The chosen role filter.
    public string? Role { get; set; }

    // true = active only, false = inactive only, empty = both.
    public bool? IsActive { get; set; }

    // Shows only deleted users; otherwise deleted users are hidden.
    public bool Deleted { get; set; }

    // The Status dropdown ("active", "inactive" or "deleted"), mapped onto IsActive and Deleted.
    public string? Status
    {
        get => Deleted ? "deleted" : IsActive switch { true => "active", false => "inactive", null => null };
        set
        {
            Deleted = value == "deleted";
            IsActive = value switch { "active" => true, "inactive" => false, _ => null };
        }
    }

    // The chosen organisation filter and its name.
    public int? OrganisationId { get; set; }

    public string? OrganisationName { get; set; }

    // Column key from UserSort; empty means name.
    public string? Sort { get; set; }

    // True = sort from Z to A.
    public bool Desc { get; set; }

    // Paging: current page, users per page, total users, total pages.
    public int Page { get; set; } = 1;

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    // The users on this page.
    public List<UserListItem> Users { get; set; } = [];

    // Numbers for the overview.
    public UserStats Stats { get; set; } = new();

    // Plain-text summary of the filters, printed on exported reports.
    public string DescribeFilters()
    {
        // Make one text for each filter in use, then join them.
        var parts = new List<string?>
        {
            string.IsNullOrWhiteSpace(Search) ? null : $"Search: {Search.Trim()}",
            string.IsNullOrEmpty(Role) ? null : $"Role: {Role}",
            Deleted ? "Status: Deleted" : null,
            IsActive is bool isActive ? $"Status: {(isActive ? "Active" : "Inactive")}" : null,
            OrganisationName is null ? null : $"Organisation: {OrganisationName}",
        }.OfType<string>().ToList();

        return parts.Count == 0 ? "All users" : string.Join(" | ", parts);
    }
}

// The names of the columns we can sort by.
public static class UserSort
{
    public const string Name = "name";
    public const string Email = "email";
    public const string Role = "role";
    public const string Organisation = "organisation";
    public const string Status = "status";
    public const string LastLogin = "lastlogin";
    public const string LastSeen = "lastseen";
}
