// FILE: WebAppFactory.cs (TEST). Helper: runs the whole website in memory, so the tests can use it without a browser.
using System.Net;
using System.Text.RegularExpressions;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ANDtr.Tests;

public sealed partial class WebAppFactory : WebApplicationFactory<Program>
{
    public const string Password = "Test-Passw0rd!";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Task? _seeding;

    public WebAppFactory() => _connection.Open();

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    // Makes a test browser that is not logged in.
    public async Task<HttpClient> CreateAnonymousClientAsync()
    {
        await EnsureSeededAsync();
        return CreateDefaultClient();
    }

    // Makes a test browser that is already logged in.
    public Task<HttpClient> CreateSignedInClientAsync(string role) =>
        CreateSignedInClientAsync($"{role.ToLowerInvariant()}@test.local", Password);

    // Makes a test browser that is already logged in.
    public async Task<HttpClient> CreateSignedInClientAsync(string email, string password)
    {
        var client = await CreateAnonymousClientAsync();

        var response = await LoginAsync(client, email, password);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    // Fills in and sends the login form.
    public Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        PostFormAsync(client, "/Account/Login", new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false",
        });

    // Loads the form page for its antiforgery token, then posts the fields to the same path.
    public async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string path, Dictionary<string, string> fields, string? formPagePath = null)
    {
        var formPage = await client.GetAsync(formPagePath ?? path);
        formPage.EnsureSuccessStatusCode();
        fields["__RequestVerificationToken"] =
            AntiforgeryToken().Match(await formPage.Content.ReadAsStringAsync()).Groups[1].Value;

        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
    }

    // Adds an extra user for tests that change account state, so the shared role users stay intact.
    public async Task<ApplicationUser> CreateUserAsync(string email, string role, int? organisationId = null)
    {
        await EnsureSeededAsync();

        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = email,
            OrganisationId = organisationId,
        };
        Assert.True((await userManager.CreateAsync(user, Password)).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
        return user;
    }

    // Marks a user as deleted, the same way the admin Delete button does (hidden, switched off, kept).
    public async Task DeleteAsync(string userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        user.DeletedAt = DateTime.UtcNow;
        user.IsActive = false;
        await db.SaveChangesAsync();
    }

    // Switches a user on or off.
    public async Task SetActiveAsync(string userId, bool isActive)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        user.IsActive = isActive;
        await db.SaveChangesAsync();
    }

    // Reads when a user last logged in.
    public async Task<DateTime?> GetLastLoginAsync(string userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Users.Where(u => u.Id == userId).Select(u => u.LastLoginAt).SingleAsync();
    }

    // Reads a user's "last seen" time and whether they are marked online.
    public async Task<(DateTime? LastSeenAt, bool IsOnline)> GetPresenceAsync(string userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
        return (user.LastSeenAt, user.IsOnline);
    }

    // Cleans up when the tests are finished.
    public override async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }

    // Replaces the real database with the in-memory one.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));
        });
    }

    private HttpClient CreateDefaultClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
    });

    // Makes sure the test data is created only once.
    private async Task EnsureSeededAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _seeding ??= SeedAsync();
        }
        finally
        {
            _gate.Release();
        }

        await _seeding;
    }

    // Creates the database, the roles and one user for each role.
    private async Task SeedAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var role in Roles.All)
        {
            await roleManager.CreateAsync(new IdentityRole(role));

            var email = $"{role.ToLowerInvariant()}@test.local";
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
            await userManager.CreateAsync(user, Password);
            await userManager.AddToRoleAsync(user, role);
        }
    }
}
