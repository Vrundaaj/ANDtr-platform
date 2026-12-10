// FILE: OrganisationServiceTests.cs (TEST). Tests the rules in OrganisationService.cs.
// Each test has three steps: prepare the data, do the action, check the result with Assert.
using System.Security.Claims;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ANDtr.Tests;

// Unit tests for OrganisationService: organisations (A2) and the customer privacy helpers.
public sealed class OrganisationServiceTests : IAsyncLifetime
{
    private ServiceTestHost _host = null!;

    // Runs before each test: prepares what it needs.
    public async Task InitializeAsync() => _host = await ServiceTestHost.CreateAsync();

    // Cleans up when the tests are finished.
    public async Task DisposeAsync() => await _host.DisposeAsync();

    // ---- Create, edit and delete (A2-01, A2-04) ----

    // Test: Create Async / With Valid Details / Appears In List.
    [Fact]
    public async Task CreateAsync_WithValidDetails_AppearsInList()
    {
        var result = await RunAsync(s => s.CreateAsync(NewOrganisation("MedCare Ltd")));

        Assert.True(result.Succeeded);
        var organisation = Assert.Single(await RunAsync(s => s.ListAsync(search: null)));
        Assert.Equal("MedCare Ltd", organisation.Name);
        Assert.Equal("contact@medcare.co.uk", organisation.ContactEmail);
    }

    // Test: Create Async / With Name Already Used In Another Case / Is Refused.
    [Fact]
    public async Task CreateAsync_WithNameAlreadyUsedInAnotherCase_IsRefused()
    {
        await RunAsync(s => s.CreateAsync(NewOrganisation("MedCare Ltd")));

        var result = await RunAsync(s => s.CreateAsync(NewOrganisation("medcare ltd")));

        Assert.Contains(result.Errors, e => e.Field == nameof(OrganisationFormViewModel.Name));
        Assert.Single(await RunAsync(s => s.ListAsync(search: null)));
    }

    // Test: Update Async / With New Details / Saves Them.
    [Fact]
    public async Task UpdateAsync_WithNewDetails_SavesThem()
    {
        var id = await _host.AddOrganisationAsync("HealthPlus");
        var model = NewOrganisation("HealthPlus Group");
        model.Id = id;

        var result = await RunAsync(s => s.UpdateAsync(model));

        Assert.True(result.Succeeded);
        Assert.Equal("HealthPlus Group", (await RunAsync(s => s.GetForEditAsync(id)))!.Name);
    }

    // Test: Delete Async / With Users / Is Blocked With Message.
    [Fact]
    public async Task DeleteAsync_WithUsers_IsBlockedWithMessage()
    {
        var id = await _host.AddOrganisationAsync("HealthPlus");
        await _host.AddUserAsync("sam@healthplus.com", Roles.Customer, id);
        await _host.AddUserAsync("ravi@healthplus.com", Roles.Customer, id);

        var result = await RunAsync(s => s.DeleteAsync(id));

        Assert.False(result.Succeeded);
        Assert.Contains("still has 2 users", result.Errors[0].Message);
        Assert.NotNull(await RunAsync(s => s.GetForEditAsync(id)));
    }

    // Test: Delete Async / With Shared Reviews / Is Blocked.
    [Fact]
    public async Task DeleteAsync_WithSharedReviews_IsBlocked()
    {
        var id = await _host.AddOrganisationAsync("HealthPlus");
        var employee = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        await _host.AddReviewAsync(employee.Id, id);

        var result = await RunAsync(s => s.DeleteAsync(id));

        Assert.False(result.Succeeded);
        Assert.Contains("shared review", result.Errors[0].Message);
    }

    // Test: Delete Async / With No Users Or Reviews / Deletes.
    [Fact]
    public async Task DeleteAsync_WithNoUsersOrReviews_Deletes()
    {
        var id = await _host.AddOrganisationAsync("CarePoint Clinics");

        var result = await RunAsync(s => s.DeleteAsync(id));

        Assert.True(result.Succeeded);
        Assert.Null(await RunAsync(s => s.GetForEditAsync(id)));
    }

    // ---- Customer privacy (A2-05, A2-06) ----

    // Test: Shared With / Returns Only That Organisations Shared Reviews.
    [Fact]
    public async Task SharedWith_ReturnsOnlyThatOrganisationsSharedReviews()
    {
        var orgA = await _host.AddOrganisationAsync("Org A");
        var orgB = await _host.AddOrganisationAsync("Org B");
        var employee = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var sharedWithA = await _host.AddReviewAsync(employee.Id, orgA);
        await _host.AddReviewAsync(employee.Id, orgB);
        await _host.AddReviewAsync(employee.Id, sharedWithOrganisationId: null);

        var visible = await RunAsync(s => s.SharedWith(orgA).Select(r => r.Id).ToListAsync());

        Assert.Equal([sharedWithA], visible);
    }

    // Test: Can View Review Async / Review Shared With Own Organisation / Returns True.
    [Fact]
    public async Task CanViewReviewAsync_ReviewSharedWithOwnOrganisation_ReturnsTrue()
    {
        var orgA = await _host.AddOrganisationAsync("Org A");
        var customer = await _host.AddUserAsync("ana@orga.com", Roles.Customer, orgA);
        var employee = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var reviewId = await _host.AddReviewAsync(employee.Id, orgA);

        Assert.True(await RunAsync(s => s.CanViewReviewAsync(PrincipalFor(customer), reviewId)));
    }

    // Test: Can View Review Async / Review Shared With Another Organisation / Returns False.
    [Fact]
    public async Task CanViewReviewAsync_ReviewSharedWithAnotherOrganisation_ReturnsFalse()
    {
        var orgA = await _host.AddOrganisationAsync("Org A");
        var orgB = await _host.AddOrganisationAsync("Org B");
        var orgBCustomer = await _host.AddUserAsync("ben@orgb.com", Roles.Customer, orgB);
        var employee = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var orgAReview = await _host.AddReviewAsync(employee.Id, orgA);

        Assert.False(await RunAsync(s => s.CanViewReviewAsync(PrincipalFor(orgBCustomer), orgAReview)));
    }

    // Test: Can View Review Async / User Without Organisation / Returns False.
    [Fact]
    public async Task CanViewReviewAsync_UserWithoutOrganisation_ReturnsFalse()
    {
        var orgA = await _host.AddOrganisationAsync("Org A");
        var employee = await _host.AddUserAsync("tom@andtr.com", Roles.Employee);
        var reviewId = await _host.AddReviewAsync(employee.Id, orgA);

        Assert.False(await RunAsync(s => s.CanViewReviewAsync(PrincipalFor(employee), reviewId)));
    }

    // Test: Get Organisation Id Async / For Customer / Returns Their Organisation.
    [Fact]
    public async Task GetOrganisationIdAsync_ForCustomer_ReturnsTheirOrganisation()
    {
        var orgA = await _host.AddOrganisationAsync("Org A");
        var customer = await _host.AddUserAsync("ana@orga.com", Roles.Customer, orgA);

        Assert.Equal(orgA, await RunAsync(s => s.GetOrganisationIdAsync(PrincipalFor(customer))));
    }

    // ---- Helpers ----

    private static OrganisationFormViewModel NewOrganisation(string name) => new()
    {
        Name = name,
        ContactEmail = "contact@medcare.co.uk",
    };

    private static ClaimsPrincipal PrincipalFor(ApplicationUser user) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.Id)], "Test"));

    private Task<T> RunAsync<T>(Func<OrganisationService, Task<T>> action) =>
        _host.RunAsync(sp => action(sp.GetRequiredService<OrganisationService>()));
}
