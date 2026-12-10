// FILE: Presence.cs (HELPER). WhatsApp-style "Online" / "last seen" text for the admin pages.
namespace ANDtr.Web.Models;

public static class Presence
{
    // Someone counts as online if they opened a page in the last 5 minutes and have not logged out.
    // The 5 minutes cover people who just close the browser without logging out.
    public static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(5);

    // True when the user is online right now.
    public static bool IsOnline(bool isOnline, DateTime? lastSeenUtc, DateTime? nowUtc = null) =>
        isOnline && lastSeenUtc is DateTime seen && (nowUtc ?? DateTime.UtcNow) - seen < OnlineWindow;

    // "Online", "last seen today at 14:32", "last seen yesterday at 09:10",
    // "last seen Monday at 18:05" (this week), "last seen 12/11/2026" or "Never".
    public static string Describe(bool isOnline, DateTime? lastSeenUtc, DateTime? nowUtc = null)
    {
        if (lastSeenUtc is null)
        {
            return "Never";
        }

        var now = nowUtc ?? DateTime.UtcNow;
        if (IsOnline(isOnline, lastSeenUtc, now))
        {
            return "Online";
        }

        // Compare calendar days in the computer's own time zone, as people read them.
        var seen = lastSeenUtc.Value.ToLocalTime();
        var today = now.ToLocalTime().Date;
        var time = seen.ToString("HH:mm");
        return (today - seen.Date).Days switch
        {
            0 => $"last seen today at {time}",
            1 => $"last seen yesterday at {time}",
            < 7 and > 1 => $"last seen {seen:dddd} at {time}",
            _ => $"last seen {seen:dd/MM/yyyy}",
        };
    }
}
