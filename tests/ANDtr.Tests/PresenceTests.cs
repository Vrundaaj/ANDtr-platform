// FILE: PresenceTests.cs (TEST). Tests for the WhatsApp-style "Online" / "last seen" feature.
using ANDtr.Web.Data;
using ANDtr.Web.Models;

namespace ANDtr.Tests;

// The "last seen" wording (Presence.Describe).
public sealed class PresenceTextTests
{
    // A fixed "now" (built from local time, as people read it) so the tests always give the same answer.
    private static readonly DateTime Now = new DateTime(2026, 12, 3, 15, 0, 0, DateTimeKind.Local).ToUniversalTime();

    private static DateTime LocalUtc(int day, int hour, int minute) =>
        new DateTime(2026, 12, day, hour, minute, 0, DateTimeKind.Local).ToUniversalTime();

    // Test: never seen at all.
    [Fact]
    public void Describe_NeverSeen_SaysNever() =>
        Assert.Equal("Never", Presence.Describe(false, null, Now));

    // Test: signed in and seen 2 minutes ago counts as online.
    [Fact]
    public void Describe_SignedInAndRecent_SaysOnline() =>
        Assert.Equal("Online", Presence.Describe(true, Now.AddMinutes(-2), Now));

    // Test: signed in but nothing for 10 minutes (browser closed) is not online any more.
    [Fact]
    public void Describe_SignedInButIdle_SaysLastSeenToday() =>
        Assert.Equal("last seen today at 14:50", Presence.Describe(true, Now.AddMinutes(-10), Now));

    // Test: logged out a minute ago is not online.
    [Fact]
    public void Describe_LoggedOut_IsNotOnline() =>
        Assert.Equal("last seen today at 14:59", Presence.Describe(false, Now.AddMinutes(-1), Now));

    // Test: yesterday shows "yesterday" and the time.
    [Fact]
    public void Describe_Yesterday_SaysYesterday() =>
        Assert.Equal("last seen yesterday at 09:10", Presence.Describe(false, LocalUtc(2, 9, 10), Now));

    // Test: earlier this week shows the day name (3 days ago here).
    [Fact]
    public void Describe_ThisWeek_ShowsTheDayName()
    {
        var seen = new DateTime(2026, 11, 30, 9, 10, 0, DateTimeKind.Local);
        Assert.Equal($"last seen {seen:dddd} at 09:10", Presence.Describe(false, seen.ToUniversalTime(), Now));
    }

    // Test: more than a week ago shows just the date.
    [Fact]
    public void Describe_OverAWeekAgo_ShowsTheDate()
    {
        var seen = new DateTime(2026, 11, 20, 9, 10, 0, DateTimeKind.Local).ToUniversalTime();
        Assert.Equal("last seen 20/11/2026", Presence.Describe(false, seen, Now));
    }
}

// The real app: opening a page saves "last seen", logging out marks the user offline.
public sealed class LastSeenTests(WebAppFactory factory) : IClassFixture<WebAppFactory>
{
    // Test: opening a page marks the user online with a fresh "last seen" time.
    [Fact]
    public async Task OpeningAPage_SavesLastSeenAndOnline()
    {
        var user = await factory.CreateUserAsync("seen@test.local", Roles.Employee);
        var client = await factory.CreateSignedInClientAsync("seen@test.local", WebAppFactory.Password);

        await client.GetAsync("/Search");

        var (lastSeen, isOnline) = await factory.GetPresenceAsync(user.Id);
        Assert.True(isOnline);
        Assert.NotNull(lastSeen);
        Assert.True(DateTime.UtcNow - lastSeen!.Value < TimeSpan.FromMinutes(1));
    }

    // Test: logging out marks the user offline straight away.
    [Fact]
    public async Task Logout_MarksTheUserOffline()
    {
        var user = await factory.CreateUserAsync("seen-logout@test.local", Roles.Employee);
        var client = await factory.CreateSignedInClientAsync("seen-logout@test.local", WebAppFactory.Password);
        await client.GetAsync("/Search");

        await factory.PostFormAsync(client, "/Account/Logout", [], formPagePath: "/Search");

        var (lastSeen, isOnline) = await factory.GetPresenceAsync(user.Id);
        Assert.False(isOnline);
        Assert.NotNull(lastSeen);
    }

    // Test: the admin Users page shows a "Last seen" column, with the admin themself "Online".
    [Fact]
    public async Task AdminUsersPage_ShowsLastSeenColumnAndOnline()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var html = await admin.GetStringAsync("/Admin/Users");

        Assert.Contains("Last seen", html);
        Assert.Contains("presence is-online", html);
    }

    // Test: the top bar has a profile card with the signed-in user's email.
    [Fact]
    public async Task TopBar_ShowsProfileCardWithEmail()
    {
        var admin = await factory.CreateSignedInClientAsync(Roles.Admin);

        var html = await admin.GetStringAsync("/Admin/Users");

        Assert.Contains("profile-card", html);
        Assert.Contains("mailto:admin@test.local", html);
        Assert.Contains("Member since", html);
    }
}
