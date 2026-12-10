// FILE: AccessReport.cs (PAGE DATA). The data printed in the exported report.
namespace ANDtr.Web.Models;

// Everything printed on the exported user access report (Excel and PDF).
public class AccessReport
{
    // When the report was made.
    public DateTime GeneratedAt { get; set; }

    // Who made it.
    public string GeneratedBy { get; set; } = string.Empty;

    // Which filters were used.
    public string Filters { get; set; } = string.Empty;

    // The totals.
    public UserStats Stats { get; set; } = new();

    // The users in the report.
    public List<UserListItem> Users { get; set; } = [];
}
