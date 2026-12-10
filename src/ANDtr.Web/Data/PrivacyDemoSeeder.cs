// FILE: PrivacyDemoSeeder.cs (DATABASE). Demo data to show that customers cannot see each other's reviews.
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Data;

// Development-only demo data for testing customer privacy by hand (A2-05, A2-06):
// two organisations, one customer in each, and one review shared with Org A only.
public sealed class PrivacyDemoSeeder(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IConfiguration configuration,
    ILogger<PrivacyDemoSeeder> logger)
{
    // Names and emails used in the demo data.
    public const string OrgAName = "Org A - MedCare Ltd";
    public const string OrgBName = "Org B - HealthPlus";
    public const string CustomerAEmail = "customer-a@demo.local";
    public const string CustomerBEmail = "customer-b@demo.local";
    public const string ReviewName = "Anaesthesia machines - risk review";

    // The main method.
    public async Task SeedAsync()
    {
        // The demo customers reuse the test customer's password, so no password lives in code.
        var password = configuration["Seed:Customer:Password"];
        var employeeEmail = configuration["Seed:Employee:Email"];
        var employee = employeeEmail is null ? null : await userManager.FindByEmailAsync(employeeEmail);
        // The needed secrets are missing: skip and write a warning.
        if (string.IsNullOrWhiteSpace(password) || employee is null)
        {
            logger.LogWarning("Skipping privacy demo data: the Seed:Customer and Seed:Employee secrets are needed (see SETUP.md).");
            return;
        }

        // Create two organisations, one customer in each, and a review for Org A only.
        var orgA = await EnsureOrganisationAsync(OrgAName, "contact@medcare.demo");
        var orgB = await EnsureOrganisationAsync(OrgBName, "info@healthplus.demo");
        await EnsureCustomerAsync(CustomerAEmail, "Vimal Joshi", orgA.Id, password);
        await EnsureCustomerAsync(CustomerBEmail, "Charmi Joshi", orgB.Id, password);
        await EnsureReviewAsync(employee.Id, orgA.Id);
    }

    // Finds an organisation, or creates it if missing.
    private async Task<CustomerOrganisation> EnsureOrganisationAsync(string name, string contactEmail)
    {
        var organisation = await db.CustomerOrganisations.FirstOrDefaultAsync(o => o.Name == name);
        if (organisation is null)
        {
            organisation = new CustomerOrganisation { Name = name, ContactEmail = contactEmail, CreatedAt = DateTime.UtcNow };
            db.CustomerOrganisations.Add(organisation);
            await db.SaveChangesAsync();
        }

        return organisation;
    }

    // Creates a demo customer, unless it already exists.
    private async Task EnsureCustomerAsync(string email, string fullName, int organisationId, string password)
    {
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return;
        }

        // Build the customer.
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            OrganisationId = organisationId,
            CreatedAt = DateTime.UtcNow,
        };

        // Save the customer, then give them the Customer role.
        var result = await userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await userManager.AddToRoleAsync(user, Roles.Customer);
        }

        // Something failed: write a warning.
        if (!result.Succeeded)
        {
            logger.LogWarning("Could not create demo customer {Email}: {Errors}", email,
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }

    // One review shared with Org A, holding a few anaesthesia machine recalls, a comment the customer
    // can see and an internal comment they must not see.
    private async Task EnsureReviewAsync(string employeeId, int orgAId)
    {
        // Already created before: stop.
        if (await db.RiskReviews.AnyAsync(r => r.Name == ReviewName))
        {
            return;
        }

        var now = DateTime.UtcNow;
        // Build the review and mark it as shared with Org A.
        var review = new RiskReview
        {
            Name = ReviewName,
            OwnerId = employeeId,
            OrganisationId = orgAId,
            CreatedAt = now.AddDays(-2),
            SharedAt = now.AddDays(-1),
        };

        // Add three anaesthesia machine notices to it.
        var notices = await db.Notices
            .Where(n => n.ProductCodeName == "GAS-MACHINE, ANESTHESIA")
            .OrderBy(n => n.Id)
            .Take(3)
            .ToListAsync();
        foreach (var notice in notices)
        {
            review.ReviewNotices.Add(new ReviewNotice { Notice = notice, AddedAt = now.AddDays(-2) });
        }

        // Comment 1: the customer can see this.
        review.Comments.Add(new Comment
        {
            AuthorId = employeeId,
            Body = "These recalls affect anaesthesia workstations similar to the models in your theatres. "
                + "Please check serial numbers against the recall notices and confirm any affected units.",
            CreatedAt = now.AddDays(-1),
        });
        // Comment 2: internal, the customer must NOT see this.
        review.Comments.Add(new Comment
        {
            AuthorId = employeeId,
            Body = "Internal: confirm with the supplier before discussing replacement dates.",
            IsInternal = true,
            CreatedAt = now.AddDays(-1),
        });

        // Save everything.
        db.RiskReviews.Add(review);
        await db.SaveChangesAsync();
    }
}
