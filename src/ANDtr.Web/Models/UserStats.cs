// FILE: UserStats.cs (PAGE DATA). Numbers and chart data for the users overview.
namespace ANDtr.Web.Models;

// One bar or slice in a chart: its label and number.
public record ChartItem(string Label, int Value);

// Headline numbers and chart data for the users overview.
public class UserStats
{
    public const int DormantAfterDays = 90;

    // Number of users: all, active, inactive, locked.
    public int Total { get; set; }

    public int Active { get; set; }

    public int Inactive { get; set; }

    public int Locked { get; set; }

    // Active accounts with no login in the last DormantAfterDays days - candidates to deactivate (A3).
    public int Dormant { get; set; }

    // Data for the two charts.
    public List<ChartItem> ByRole { get; set; } = [];

    public List<ChartItem> CustomersByOrganisation { get; set; } = [];
}
