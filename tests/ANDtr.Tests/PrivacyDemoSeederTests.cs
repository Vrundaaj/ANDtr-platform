// FILE: PrivacyDemoSeederTests.cs (TEST). Tests that the privacy demo data is created correctly.
// Each test has three steps: prepare the data, do the action, check the result with Assert.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace ANDtr.Tests;

public sealed class PrivacyDemoSeederTests : IAsyncLifetime
{
    private ServiceTestHost _host = null!;

    // Runs before each test: prepares what it needs.
    public async Task InitializeAsync() => _host = await ServiceTestHost.CreateAsync();

    // Cleans up when the tests are finished.
    public async Task DisposeAsync() => await _host.DisposeAsync();

    // Test: Seed Async / Run Twice / Creates One Review Shared With Org A Only.
    [Fact]
    public async Task SeedAsync_RunTwice_CreatesOneReviewSharedWithOrgAOnly()
    {
        await _host.AddUserAsync("employee@test.local", Roles.Employee);

        await SeedAsync();
        await SeedAsync();

        var reviews = await _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>()
            .RiskReviews.Include(r => r.Organisation).ToListAsync());
        var review = Assert.Single(reviews);
        Assert.Equal(PrivacyDemoSeeder.OrgAName, review.Organisation!.Name);
        Assert.NotNull(review.SharedAt);
        Assert.NotNull(await FindAsync(PrivacyDemoSeeder.CustomerAEmail));
        Assert.NotNull(await FindAsync(PrivacyDemoSeeder.CustomerBEmail));
    }

    // Test: Seed Async / Without Secrets / Creates Nothing.
    [Fact]
    public async Task SeedAsync_WithoutSecrets_CreatesNothing()
    {
        await SeedAsync(withSecrets: false);

        Assert.Equal(0, await _host.RunAsync(sp => sp.GetRequiredService<ApplicationDbContext>().RiskReviews.CountAsync()));
    }

    private Task SeedAsync(bool withSecrets = true) => _host.RunAsync(async sp =>
    {
        var settings = withSecrets
            ? new Dictionary<string, string?> { ["Seed:Customer:Password"] = ServiceTestHost.Password, ["Seed:Employee:Email"] = "employee@test.local" }
            : [];
        var seeder = new PrivacyDemoSeeder(
            sp.GetRequiredService<ApplicationDbContext>(),
            sp.GetRequiredService<UserManager<ApplicationUser>>(),
            new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
            NullLogger<PrivacyDemoSeeder>.Instance);
        await seeder.SeedAsync();
        return true;
    });

    private Task<ApplicationUser?> FindAsync(string email) =>
        _host.RunAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email));
}
