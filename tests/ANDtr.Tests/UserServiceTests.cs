// FILE: UserServiceTests.cs (TEST). Tests the rules in UserService.cs.
// Each test has three steps: prepare the data, do the action, check the result with Assert.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ANDtr.Tests;

// Unit tests for UserService (A1, A2, A3). Test IDs from the Users & Access test plan are noted.
public sealed class UserServiceTests : IAsyncLifetime
{
    private ServiceTestHost _host = null!;

    // Runs before each test: prepares what it needs.
    public async Task InitializeAsync() => _host = await ServiceTestHost.CreateAsync();

    // Cleans up when the tests are finished.
    public async Task DisposeAsync() => await _host.DisposeAsync();

    // ---- Create (A1-05 to A1-08, A2-03) ----

    // Test: Create Async / With Valid Details / Creates Active User In Role.
    [Fact]
    public async Task CreateAsync_WithValidDetails_CreatesActiveUserInRole()
    {
        var result = await CreateAsync(NewUser("tom@andtr.com", Roles.Employee));

        Assert.True(result.Succeeded);
        var (user, roles) = await FindAsync("tom@andtr.com");
        Assert.NotNull(user);
        Assert.True(user.IsActive);
        Assert.Equal("Tom Price", user.FullName);
        Assert.Equal([Roles.Employee], roles);
    }

    // Test: Create Async / With Phone Number / Saves It.
    [Fact]
    public async Task CreateAsync_WithPhoneNumber_SavesIt()
    {
        var model = NewUser("tom@andtr.com", Roles.Employee);
        model.PhoneNumber = "  +44 7700 900123 ";

        await CreateAsync(model);

        Assert.Equal("+44 7700 900123", (await FindAsync("tom@andtr.com")).User!.PhoneNumber);
    }

    // Test: Update Async / Clearing The Phone Box / Removes The Number.
    [Fact]
    public async Task UpdateAsync_BlankPhone_RemovesTheNumber()
    {
        var model = NewUser("tom@andtr.com", Roles.Employee);
        model.PhoneNumber = "07700 900123";
        await CreateAsync(model);
        var user = (await FindAsync("tom@andtr.com")).User!;
        var edit = await EditModelAsync(user.Id);
        Assert.Equal("07700 900123", edit.PhoneNumber);
        edit.PhoneNumber = " ";

        await UpdateAsync(edit, currentUserId: "another-admin");

        Assert.Null((await FindAsync("tom@andtr.com")).User!.PhoneNumber);
    }

    // Test: Create Async / With Duplicate Email / Is Refused.
    [Fact]
    public async Task CreateAsync_WithDuplicateEmail_IsRefused()
    {
        await CreateAsync(NewUser("tom@andtr.com", Roles.Employee));

        var result = await CreateAsync(NewUser("TOM@andtr.com", Roles.Admin));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Field == nameof(UserFormViewModel.Email));
        Assert.Equal(1, await _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().Users.CountAsync()));
    }

    // Test: Create Async / With Weak Password / Is Refused And Not Saved.
    [Fact]
    public async Task CreateAsync_WithWeakPassword_IsRefusedAndNotSaved()
    {
        var model = NewUser("tom@andtr.com", Roles.Employee);
        model.Password = "123";

        var result = await CreateAsync(model);

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Field == nameof(UserFormViewModel.Password));
        Assert.Null((await FindAsync("tom@andtr.com")).User);
    }

    // Test: Create Async / Without Password / Is Refused.
    [Fact]
    public async Task CreateAsync_WithoutPassword_IsRefused()
    {
        var model = NewUser("tom@andtr.com", Roles.Employee);
        model.Password = null;

        var result = await CreateAsync(model);

        Assert.Contains(result.Errors, e => e.Field == nameof(UserFormViewModel.Password));
    }

    // Test: Create Async / Customer Without Organisation / Is Refused.
    [Fact]
    public async Task CreateAsync_CustomerWithoutOrganisation_IsRefused()
    {
        var result = await CreateAsync(NewUser("ana@medcare.co.uk", Roles.Customer));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Field == nameof(UserFormViewModel.OrganisationId));
        Assert.Null((await FindAsync("ana@medcare.co.uk")).User);
    }

    // Test: Create Async / Customer With Organisation / Is Linked To It.
    [Fact]
    public async Task CreateAsync_CustomerWithOrganisation_IsLinkedToIt()
    {
        var organisationId = await _host.AddOrganisationAsync("MedCare Ltd");
        var model = NewUser("ana@medcare.co.uk", Roles.Customer);
        model.OrganisationId = organisationId;

        var result = await CreateAsync(model);

        Assert.True(result.Succeeded);
        Assert.Equal(organisationId, (await FindAsync("ana@medcare.co.uk")).User!.OrganisationId);
    }

    // Test: Create Async / Employee With Organisation / Stores No Organisation.
    [Fact]
    public async Task CreateAsync_EmployeeWithOrganisation_StoresNoOrganisation()
    {
        var model = NewUser("tom@andtr.com", Roles.Employee);
        model.OrganisationId = await _host.AddOrganisationAsync("MedCare Ltd");

        await CreateAsync(model);

        Assert.Null((await FindAsync("tom@andtr.com")).User!.OrganisationId);
    }

    // ---- Edit (A1-09) ----

    // Test: Update Async / Change Employee To Admin / Replaces Role.
    [Fact]
    public async Task UpdateAsync_ChangeEmployeeToAdmin_ReplacesRole()
    {
        var user = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var model = await EditModelAsync(user.Id);
        model.Role = Roles.Admin;

        var result = await UpdateAsync(model, currentUserId: "another-admin");

        Assert.True(result.Succeeded);
        Assert.Equal([Roles.Admin], (await FindAsync("tom@andtr.com")).Roles);
    }

    // Test: Update Async / With New Password / Changes Password.
    [Fact]
    public async Task UpdateAsync_WithNewPassword_ChangesPassword()
    {
        var user = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var model = await EditModelAsync(user.Id);
        model.Password = "Changed-Passw0rd";

        var result = await UpdateAsync(model, currentUserId: "another-admin");

        Assert.True(result.Succeeded);
        Assert.True(await _host.RunAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            return await userManager.CheckPasswordAsync((await userManager.FindByIdAsync(user.Id))!, "Changed-Passw0rd");
        }));
    }

    // Test: Update Async / With Email Of Another User / Is Refused.
    [Fact]
    public async Task UpdateAsync_WithEmailOfAnotherUser_IsRefused()
    {
        await _host.AddUserAsync("jo@andtr.com", Roles.Employee);
        var user = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var model = await EditModelAsync(user.Id);
        model.Email = "jo@andtr.com";

        var result = await UpdateAsync(model, currentUserId: "another-admin");

        Assert.Contains(result.Errors, e => e.Field == nameof(UserFormViewModel.Email));
    }

    // Test: Update Async / Removing Own Admin Role / Is Refused.
    [Fact]
    public async Task UpdateAsync_RemovingOwnAdminRole_IsRefused()
    {
        var admin = await _host.AddUserAsync("priya@andtr.com", Roles.Admin);
        var model = await EditModelAsync(admin.Id);
        model.Role = Roles.Employee;

        var result = await UpdateAsync(model, currentUserId: admin.Id);

        Assert.False(result.Succeeded);
        Assert.Equal([Roles.Admin], (await FindAsync("priya@andtr.com")).Roles);
    }

    // ---- Deactivate / reactivate (A3) ----

    // Test: Set Active Async / Deactivate / Sets Is Active False.
    [Fact]
    public async Task SetActiveAsync_Deactivate_SetsIsActiveFalse()
    {
        var user = await _host.AddUserAsync("sam@healthplus.com", Roles.Employee);

        var result = await SetActiveAsync(user.Id, isActive: false);

        Assert.True(result.Succeeded);
        Assert.False((await FindAsync("sam@healthplus.com")).User!.IsActive);
    }

    // Test: Set Active Async / Deactivate / Keeps The Users Comments.
    [Fact]
    public async Task SetActiveAsync_Deactivate_KeepsTheUsersComments()
    {
        var user = await _host.AddUserAsync("sam@andtr.com", Roles.Employee);
        var reviewId = await _host.AddReviewAsync(user.Id, sharedWithOrganisationId: null);
        await _host.RunAsync(async sp =>
        {
            var db = sp.GetRequiredService<ApplicationDbContext>();
            db.Comments.Add(new Comment { RiskReviewId = reviewId, AuthorId = user.Id, Body = "Check lot numbers", CreatedAt = DateTime.UtcNow });
            return await db.SaveChangesAsync();
        });

        await SetActiveAsync(user.Id, isActive: false);

        var comments = await _host.RunAsync(sp =>
            sp.GetRequiredService<ApplicationDbContext>().Comments.Where(c => c.AuthorId == user.Id).ToListAsync());
        Assert.Single(comments);
        Assert.NotNull((await FindAsync("sam@andtr.com")).User);
    }

    // Test: Set Active Async / Reactivate / Sets Is Active True.
    [Fact]
    public async Task SetActiveAsync_Reactivate_SetsIsActiveTrue()
    {
        var user = await _host.AddUserAsync("sam@healthplus.com", Roles.Employee);
        await SetActiveAsync(user.Id, isActive: false);

        var result = await SetActiveAsync(user.Id, isActive: true);

        Assert.True(result.Succeeded);
        Assert.True((await FindAsync("sam@healthplus.com")).User!.IsActive);
    }

    // Test: Set Active Async / Own Account / Is Refused.
    [Fact]
    public async Task SetActiveAsync_OwnAccount_IsRefused()
    {
        var admin = await _host.AddUserAsync("priya@andtr.com", Roles.Admin);

        var result = await _host.RunAsync(sp =>
            sp.GetRequiredService<UserService>().SetActiveAsync(admin.Id, isActive: false, currentUserId: admin.Id));

        Assert.False(result.Succeeded);
        Assert.True((await FindAsync("priya@andtr.com")).User!.IsActive);
    }

    // ---- Delete and restore ----

    // Test: Delete Async / User With Review / Moves To Deleted List And Keeps Review.
    [Fact]
    public async Task DeleteAsync_UserWithReview_MovesToDeletedListAndKeepsReview()
    {
        var user = await _host.AddUserAsync("sam@andtr.com", Roles.Employee);
        await _host.AddReviewAsync(user.Id, sharedWithOrganisationId: null);

        var result = await DeleteAsync(user.Id, currentUserId: "another-admin");

        Assert.True(result.Succeeded);
        var deleted = (await FindAsync("sam@andtr.com")).User!;
        Assert.NotNull(deleted.DeletedAt);
        Assert.False(deleted.IsActive);
        Assert.Equal(1, await _host.RunAsync(sp =>
            sp.GetRequiredService<ApplicationDbContext>().RiskReviews.CountAsync(r => r.OwnerId == user.Id)));
    }

    // Test: Search Async / Deleted User / Only Shown In Deleted List.
    [Fact]
    public async Task SearchAsync_DeletedUser_OnlyShownInDeletedList()
    {
        var deleted = await _host.AddUserAsync("sam@andtr.com", Roles.Employee);
        await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        await DeleteAsync(deleted.Id, currentUserId: "another-admin");

        var main = await SearchAsync(new UserListViewModel());
        var deletedList = await SearchAsync(new UserListViewModel { Status = "deleted" });

        Assert.Equal(["tom@andtr.com"], main.Users.Select(u => u.Email));
        Assert.Equal(["sam@andtr.com"], deletedList.Users.Select(u => u.Email));
    }

    // Test: Get Stats Async / Deleted User / Is Not Counted.
    [Fact]
    public async Task GetStatsAsync_DeletedUser_IsNotCounted()
    {
        var deleted = await _host.AddUserAsync("sam@andtr.com", Roles.Employee);
        await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        await DeleteAsync(deleted.Id, currentUserId: "another-admin");

        var stats = await _host.RunAsync(sp => sp.GetRequiredService<UserService>().GetStatsAsync());

        Assert.Equal(1, stats.Total);
        Assert.Equal(0, stats.Inactive);
        Assert.Equal(1, stats.ByRole.Single(c => c.Label == Roles.Employee).Value);
    }

    // Test: Restore Async / Deleted User / Is Active And Listed Again.
    [Fact]
    public async Task RestoreAsync_DeletedUser_IsActiveAndListedAgain()
    {
        var user = await _host.AddUserAsync("sam@andtr.com", Roles.Employee);
        await DeleteAsync(user.Id, currentUserId: "another-admin");

        var result = await _host.RunAsync(sp => sp.GetRequiredService<UserService>().RestoreAsync(user.Id));

        Assert.True(result.Succeeded);
        var restored = (await FindAsync("sam@andtr.com")).User!;
        Assert.Null(restored.DeletedAt);
        Assert.True(restored.IsActive);
    }

    // Test: Set Active Async / Deleted User / Is Refused.
    [Fact]
    public async Task SetActiveAsync_DeletedUser_IsRefused()
    {
        var user = await _host.AddUserAsync("sam@andtr.com", Roles.Employee);
        await DeleteAsync(user.Id, currentUserId: "another-admin");

        var result = await SetActiveAsync(user.Id, isActive: true);

        Assert.False(result.Succeeded);
        Assert.False((await FindAsync("sam@andtr.com")).User!.IsActive);
    }

    // Test: Delete Async / Own Account / Is Refused.
    [Fact]
    public async Task DeleteAsync_OwnAccount_IsRefused()
    {
        var admin = await _host.AddUserAsync("priya@andtr.com", Roles.Admin);

        var result = await DeleteAsync(admin.Id, currentUserId: admin.Id);

        Assert.False(result.Succeeded);
        Assert.NotNull((await FindAsync("priya@andtr.com")).User);
    }

    // ---- Users list ----

    // Test: Search Async / With Role And Status Filters / Returns Only Matching Users.
    [Fact]
    public async Task SearchAsync_WithRoleAndStatusFilters_ReturnsOnlyMatchingUsers()
    {
        await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var inactive = await _host.AddUserAsync("jo@andtr.com", Roles.Employee);
        await _host.AddUserAsync("priya@andtr.com", Roles.Admin);
        await SetActiveAsync(inactive.Id, isActive: false);

        var page = await _host.RunAsync(sp => sp.GetRequiredService<UserService>()
            .SearchAsync(new UserListViewModel { Role = Roles.Employee, IsActive = true }));

        var user = Assert.Single(page.Users);
        Assert.Equal("tom@andtr.com", user.Email);
        Assert.Equal(Roles.Employee, user.Role);
    }

    // Test: Search Async / Sort By Email Descending / Orders Users By Email.
    [Fact]
    public async Task SearchAsync_SortByEmailDescending_OrdersUsersByEmail()
    {
        await _host.AddUserAsync("ana@andtr.com", Roles.Employee);
        await _host.AddUserAsync("zoe@andtr.com", Roles.Employee);
        await _host.AddUserAsync("mo@andtr.com", Roles.Employee);

        var page = await _host.RunAsync(sp => sp.GetRequiredService<UserService>()
            .SearchAsync(new UserListViewModel { Sort = UserSort.Email, Desc = true }));

        Assert.Equal(["zoe@andtr.com", "mo@andtr.com", "ana@andtr.com"], page.Users.Select(u => u.Email));
    }

    // Test: Search Async / With More Users Than A Page / Returns One Page But Counts All.
    [Fact]
    public async Task SearchAsync_WithMoreUsersThanAPage_ReturnsOnePageButCountsAll()
    {
        for (var i = 0; i < UserService.PageSize + 2; i++)
        {
            await _host.AddUserAsync($"user{i:00}@andtr.com", Roles.Employee);
        }

        var page = await _host.RunAsync(sp => sp.GetRequiredService<UserService>()
            .SearchAsync(new UserListViewModel { Page = 2 }));

        Assert.Equal(UserService.PageSize + 2, page.TotalCount);
        Assert.Equal(2, page.TotalPages);
        Assert.Equal(2, page.Users.Count);
    }

    // ---- Overview, export, unlock and login tracking ----

    // Test: Get Stats Async / Counts Users By Role Status And Organisation.
    [Fact]
    public async Task GetStatsAsync_CountsUsersByRoleStatusAndOrganisation()
    {
        var organisationId = await _host.AddOrganisationAsync("MedCare Ltd");
        await _host.AddUserAsync("priya@andtr.com", Roles.Admin);
        var inactive = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        await _host.AddUserAsync("ana@medcare.co.uk", Roles.Customer, organisationId);
        await _host.AddUserAsync("ben@medcare.co.uk", Roles.Customer, organisationId);
        await SetActiveAsync(inactive.Id, isActive: false);

        var stats = await _host.RunAsync(sp => sp.GetRequiredService<UserService>().GetStatsAsync());

        Assert.Equal(4, stats.Total);
        Assert.Equal(3, stats.Active);
        Assert.Equal(1, stats.Inactive);
        Assert.Equal(3, stats.Dormant);
        Assert.Equal([new ChartItem(Roles.Admin, 1), new ChartItem(Roles.Employee, 1), new ChartItem(Roles.Customer, 2)], stats.ByRole);
        Assert.Equal(new ChartItem("MedCare Ltd", 2), Assert.Single(stats.CustomersByOrganisation));
    }

    // Test: List All Async / Ignores Paging And Keeps Filters.
    [Fact]
    public async Task ListAllAsync_IgnoresPagingAndKeepsFilters()
    {
        for (var i = 0; i < UserService.PageSize + 3; i++)
        {
            await _host.AddUserAsync($"emp{i:00}@andtr.com", Roles.Employee);
        }
        await _host.AddUserAsync("priya@andtr.com", Roles.Admin);

        var users = await _host.RunAsync(sp => sp.GetRequiredService<UserService>()
            .ListAllAsync(new UserListViewModel { Role = Roles.Employee }));

        Assert.Equal(UserService.PageSize + 3, users.Count);
        Assert.All(users, u => Assert.Equal(Roles.Employee, u.Role));
    }

    // Test: Unlock Async / Locked Out User / Clears The Lockout.
    [Fact]
    public async Task UnlockAsync_LockedOutUser_ClearsTheLockout()
    {
        var user = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        await _host.RunAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            return await userManager.SetLockoutEndDateAsync((await userManager.FindByIdAsync(user.Id))!, DateTimeOffset.UtcNow.AddMinutes(5));
        });

        var result = await _host.RunAsync(sp => sp.GetRequiredService<UserService>().UnlockAsync(user.Id));

        Assert.True(result.Succeeded);
        var page = await _host.RunAsync(sp => sp.GetRequiredService<UserService>().SearchAsync(new UserListViewModel()));
        Assert.False(Assert.Single(page.Users).IsLocked);
    }

    // Test: Record Login Async / Sets Last Login Time.
    [Fact]
    public async Task RecordLoginAsync_SetsLastLoginTime()
    {
        await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var before = DateTime.UtcNow;

        await _host.RunAsync(async sp =>
        {
            await sp.GetRequiredService<UserService>().RecordLoginAsync("tom@andtr.com");
            return true;
        });

        var lastLogin = (await FindAsync("tom@andtr.com")).User!.LastLoginAt;
        Assert.NotNull(lastLogin);
        Assert.InRange(lastLogin.Value, before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
    }

    // Test: a database error while saving the logout time is logged, and does not stop the logout.
    [Fact]
    public async Task RecordLogoutAsync_DatabaseError_DoesNotStopLogout()
    {
        var user = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);

        await using var scope = _host.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // This trigger makes the database refuse the update, like a real database error would.
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER RefuseLastSeen BEFORE UPDATE OF LastSeenAt ON AspNetUsers BEGIN SELECT RAISE(ABORT, 'refused'); END");

        var error = await Record.ExceptionAsync(
            () => scope.ServiceProvider.GetRequiredService<UserService>().RecordLogoutAsync(user.Id));

        Assert.Null(error);
    }

    // ---- Helpers ----

    private static UserFormViewModel NewUser(string email, string role) => new()
    {
        FullName = "Tom Price",
        Email = email,
        Password = "Strong-Passw0rd",
        ConfirmPassword = "Strong-Passw0rd",
        Role = role,
    };

    private Task<ServiceResult> CreateAsync(UserFormViewModel model) =>
        _host.RunAsync(sp => sp.GetRequiredService<UserService>().CreateAsync(model));

    private Task<ServiceResult> UpdateAsync(UserFormViewModel model, string currentUserId) =>
        _host.RunAsync(sp => sp.GetRequiredService<UserService>().UpdateAsync(model, currentUserId));

    private Task<ServiceResult> SetActiveAsync(string id, bool isActive) =>
        _host.RunAsync(sp => sp.GetRequiredService<UserService>().SetActiveAsync(id, isActive, currentUserId: "another-admin"));

    private Task<ServiceResult> DeleteAsync(string id, string currentUserId) =>
        _host.RunAsync(sp => sp.GetRequiredService<UserService>().DeleteAsync(id, currentUserId));

    private Task<UserListViewModel> SearchAsync(UserListViewModel filter) =>
        _host.RunAsync(sp => sp.GetRequiredService<UserService>().SearchAsync(filter));

    private async Task<UserFormViewModel> EditModelAsync(string id) =>
        (await _host.RunAsync(sp => sp.GetRequiredService<UserService>().GetForEditAsync(id)))!;

    private Task<(ApplicationUser? User, IList<string> Roles)> FindAsync(string email) =>
        _host.RunAsync<(ApplicationUser?, IList<string>)>(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByEmailAsync(email);
            return (user, user is null ? [] : await userManager.GetRolesAsync(user));
        });
}
