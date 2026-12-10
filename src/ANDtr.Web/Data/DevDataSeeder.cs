// FILE: DevDataSeeder.cs (DATABASE). Creates test data when the app starts on a developer's computer.
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Data;

public sealed class DevDataSeeder(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    NoticeImporter noticeImporter,
    IConfiguration configuration,
    ILogger<DevDataSeeder> logger)
{
    private const string TestOrganisationName = "Test Customer Organisation";

    // The main method. It is safe to run many times because it checks what already exists.
    public async Task SeedAsync()
    {
        // Update the database to the newest structure.
        await db.Database.MigrateAsync();

        // Create the three roles if they are missing.
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                LogIfFailed(await roleManager.CreateAsync(new IdentityRole(role)), $"create role '{role}'");
            }
        }

        // Create the test organisation.
        var organisation = await EnsureTestOrganisationAsync();

        // Create one test user for each role. Only the customer gets an organisation.
        await EnsureTestUserAsync(Roles.Employee, null);
        await EnsureTestUserAsync(Roles.Customer, organisation.Id);
        await EnsureTestUserAsync(Roles.Admin, null);

        // Import the FDA dataset.
        await noticeImporter.ImportAsync();
    }

    // Finds the test organisation, or creates it if missing.
    private async Task<CustomerOrganisation> EnsureTestOrganisationAsync()
    {
        var organisation = await db.CustomerOrganisations.FirstOrDefaultAsync(o => o.Name == TestOrganisationName);
        if (organisation is null)
        {
            organisation = new CustomerOrganisation
            {
                Name = TestOrganisationName,
                ContactEmail = "contact@test-customer.local",
                CreatedAt = DateTime.UtcNow,
            };
            db.CustomerOrganisations.Add(organisation);
            await db.SaveChangesAsync();
        }

        return organisation;
    }

    // Finds a test user, or creates one if missing.
    private async Task EnsureTestUserAsync(string role, int? organisationId)
    {
        // Read the email and password from user secrets, so no password is written in the code.
        var email = configuration[$"Seed:{role}:Email"];
        var password = configuration[$"Seed:{role}:Password"];

        // No secrets set: skip this user and write a warning.
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Skipping {Role} test user: set Seed:{Role}:Email and Seed:{Role}:Password with dotnet user-secrets (see SETUP.md).",
                role, role, role);
            return;
        }

        // Does the user already exist? If not, create it.
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = $"Test {role}",
                OrganisationId = organisationId,
                CreatedAt = DateTime.UtcNow,
            };

            if (!LogIfFailed(await userManager.CreateAsync(user, password), $"create {role} test user"))
            {
                return;
            }
        }
        else if (user.OrganisationId != organisationId || user.FullName == user.Email)
        {
            // Test users created before FullName existed were given their email as a name.
            user.OrganisationId = organisationId;
            user.FullName = user.FullName == user.Email ? $"Test {role}" : user.FullName;
            LogIfFailed(await userManager.UpdateAsync(user), $"update {role} test user");
        }

        // Make sure the user has the right role.
        if (!await userManager.IsInRoleAsync(user, role))
        {
            LogIfFailed(await userManager.AddToRoleAsync(user, role), $"add test user to role '{role}'");
        }
    }

    // Writes a warning if a step failed. Returns true if it worked.
    private bool LogIfFailed(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            logger.LogWarning("Dev seeding could not {Action}: {Errors}", action,
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        return result.Succeeded;
    }
}
