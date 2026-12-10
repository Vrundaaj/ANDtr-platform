// FILE: ReviewReassignmentServiceTests.cs (TEST). Tests the rules in ReviewReassignmentService.cs (A6).
// Each test has three steps: prepare the data, do the action, check the result with Assert.
using ANDtr.Web.Data;
using ANDtr.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ANDtr.Tests;

public sealed class ReviewReassignmentServiceTests : IAsyncLifetime
{
    private ServiceTestHost _host = null!;

    // Runs before each test: prepares what it needs.
    public async Task InitializeAsync() => _host = await ServiceTestHost.CreateAsync();

    // Cleans up when the tests are finished.
    public async Task DisposeAsync() => await _host.DisposeAsync();

    // ---- Acceptance criterion 1: an admin can change a review's owner to any active employee ----

    // Test: reassigning to an active employee changes the owner.
    [Fact]
    public async Task Reassign_ToActiveEmployee_ChangesOwner()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);

        var result = await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        Assert.True(result.Succeeded);
        Assert.Equal(newOwner.Id, await OwnerOfAsync(reviewId));
    }

    // Test: the owner can be deactivated already. That is the usual case: they have left.
    [Fact]
    public async Task Reassign_FromDeactivatedOwner_Works()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);
        await SetActiveAsync(leaver.Id, false);

        var result = await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        Assert.True(result.Succeeded);
        Assert.Equal(newOwner.Id, await OwnerOfAsync(reviewId));
    }

    // Test: a deactivated employee cannot take over, and the owner does not change.
    [Fact]
    public async Task Reassign_ToDeactivatedEmployee_IsRefused()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);
        await SetActiveAsync(newOwner.Id, false);

        var result = await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("deactivated", result.Errors[0].Message);
        Assert.Equal(leaver.Id, await OwnerOfAsync(reviewId));
    }

    // Test: only employees can own reviews, so customers and admins are refused.
    [Theory]
    [InlineData(Roles.Customer)]
    [InlineData(Roles.Admin)]
    public async Task Reassign_ToSomeoneWhoIsNotAnEmployee_IsRefused(string role)
    {
        var (leaver, _, admin) = await AddPeopleAsync();
        var other = await _host.AddUserAsync("not-employee@andtr.com", role);
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);

        var result = await ReassignAsync(reviewId, other.Id, admin.Id);

        Assert.False(result.Succeeded);
        Assert.Equal(leaver.Id, await OwnerOfAsync(reviewId));
    }

    // Test: a deleted employee cannot take over.
    [Fact]
    public async Task Reassign_ToDeletedEmployee_IsRefused()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);
        await _host.RunAsync(sp => sp.GetRequiredService<UserService>().DeleteAsync(newOwner.Id, admin.Id));

        var result = await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        Assert.False(result.Succeeded);
        Assert.Equal(leaver.Id, await OwnerOfAsync(reviewId));
    }

    // Test: giving a review to the person who already owns it is refused.
    [Fact]
    public async Task Reassign_ToCurrentOwner_IsRefused()
    {
        var (leaver, _, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);

        var result = await ReassignAsync(reviewId, leaver.Id, admin.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("already owns", result.Errors[0].Message);
    }

    // Test: a review that does not exist gives a clear error.
    [Fact]
    public async Task Reassign_MissingReview_IsRefused()
    {
        var (_, newOwner, admin) = await AddPeopleAsync();

        var result = await ReassignAsync(999, newOwner.Id, admin.Id);

        Assert.False(result.Succeeded);
        Assert.Equal("This review no longer exists.", result.Errors[0].Message);
    }

    // ---- Acceptance criterion 2: the new owner is notified, and it is recorded in the activity log ----

    // Test: the new owner gets a notification about the review.
    [Fact]
    public async Task Reassign_NotifiesTheNewOwner()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);

        await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        var notification = await _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>()
            .Notifications.SingleAsync());
        Assert.Equal(newOwner.Id, notification.UserId);
        Assert.Equal(reviewId, notification.RiskReviewId);
        Assert.False(notification.IsRead);
        Assert.Contains("was reassigned to you", notification.Message);
    }

    // Test: the activity log records which admin reassigned which review.
    [Fact]
    public async Task Reassign_IsRecordedInTheActivityLog()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);

        await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        var log = await _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().ActivityLogs.SingleAsync());
        Assert.Equal(admin.Id, log.UserId);
        Assert.Equal(ReviewReassignmentService.ActivityAction, log.Action);
        Assert.Equal(reviewId, log.RiskReviewId);
    }

    // Test: a refused reassignment sends no notification and writes no log row.
    [Fact]
    public async Task Reassign_WhenRefused_NotifiesNobodyAndLogsNothing()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var reviewId = await _host.AddReviewAsync(leaver.Id, null);
        await SetActiveAsync(newOwner.Id, false);

        await ReassignAsync(reviewId, newOwner.Id, admin.Id);

        var (notifications, logs) = await _host.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            return (await db.Notifications.CountAsync(), await db.ActivityLogs.CountAsync());
        });
        Assert.Equal(0, notifications);
        Assert.Equal(0, logs);
    }

    // ---- Reassign all ----

    // Test: every review of the leaver moves, and other people's reviews stay where they are.
    [Fact]
    public async Task ReassignAll_MovesOnlyTheLeaversReviews()
    {
        var (leaver, newOwner, admin) = await AddPeopleAsync();
        var colleague = await _host.AddUserAsync("colleague@andtr.com", Roles.Employee);
        var first = await _host.AddReviewAsync(leaver.Id, null);
        var second = await _host.AddReviewAsync(leaver.Id, null);
        var colleaguesReview = await _host.AddReviewAsync(colleague.Id, null);

        var result = await _host.RunAsync(sp => sp.GetRequiredService<ReviewReassignmentService>()
            .ReassignAllAsync(leaver.Id, newOwner.Id, admin.Id));

        Assert.True(result.Succeeded);
        Assert.Equal(newOwner.Id, await OwnerOfAsync(first));
        Assert.Equal(newOwner.Id, await OwnerOfAsync(second));
        Assert.Equal(colleague.Id, await OwnerOfAsync(colleaguesReview));
        Assert.Equal(2, await _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Notifications.CountAsync()));
    }

    // Test: the dropdown lists only other active employees.
    [Fact]
    public async Task EmployeeOptions_ListOnlyOtherActiveEmployees()
    {
        var (leaver, newOwner, _) = await AddPeopleAsync();
        var inactive = await _host.AddUserAsync("inactive@andtr.com", Roles.Employee);
        await SetActiveAsync(inactive.Id, false);
        await _host.AddUserAsync("customer@andtr.com", Roles.Customer);

        var options = await _host.RunAsync(sp => sp.GetRequiredService<ReviewReassignmentService>()
            .GetActiveEmployeeOptionsAsync(leaver.Id));

        Assert.Equal([newOwner.Id], options.Select(o => o.Value));
    }

    // ---- Helpers ----

    // A leaving employee, an employee to take over, and the admin doing it.
    private async Task<(Web.Models.ApplicationUser Leaver, Web.Models.ApplicationUser NewOwner, Web.Models.ApplicationUser Admin)> AddPeopleAsync() =>
        (await _host.AddUserAsync("leaver@andtr.com", Roles.Employee),
         await _host.AddUserAsync("new-owner@andtr.com", Roles.Employee),
         await _host.AddUserAsync("admin@andtr.com", Roles.Admin));

    private Task<ServiceResult> ReassignAsync(int reviewId, string newOwnerId, string adminId) =>
        _host.RunAsync(sp => sp.GetRequiredService<ReviewReassignmentService>().ReassignAsync(reviewId, newOwnerId, adminId));

    private Task<string> OwnerOfAsync(int reviewId) =>
        _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>()
            .RiskReviews.Where(r => r.Id == reviewId).Select(r => r.OwnerId).SingleAsync());

    private Task SetActiveAsync(string userId, bool isActive) =>
        _host.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            user.IsActive = isActive;
            return await db.SaveChangesAsync();
        });
}
