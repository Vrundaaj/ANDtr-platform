// FILE: OrganisationService.cs (BACK END). Rules for customer organisations, and the customer privacy checks.
using System.Security.Claims;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Services;

// Customer organisations (A2) and the customer privacy helpers used by the customer portal.
public sealed class OrganisationService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    ILogger<OrganisationService> logger)
{
    private const string SaveFailedMessage = "The changes could not be saved. Please try again.";

    // ---- Organisations list ----

    // Gets all organisations, or only those that match the search.
    public Task<List<OrganisationListItem>> ListAsync(string? search)
    {
        var query = db.CustomerOrganisations.AsNoTracking();

        // Search box: part of the name.
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(o => EF.Functions.Like(o.Name, $"%{search.Trim()}%"));
        }

        // Sort by name and count each organisation's users and shared reviews.
        return query
            .OrderBy(o => o.Name)
            .Select(o => new OrganisationListItem
            {
                Id = o.Id,
                Name = o.Name,
                ContactEmail = o.ContactEmail,
                UserCount = o.Users.Count,
                SharedReviewCount = o.RiskReviews.Count(r => r.SharedAt != null),
                CreatedAt = o.CreatedAt,
            })
            .ToListAsync();
    }

    // Dropdown options for the user form.
    public Task<List<SelectListItem>> GetOptionsAsync() =>
        db.CustomerOrganisations.AsNoTracking()
            .OrderBy(o => o.Name)
            .Select(o => new SelectListItem(o.Name, o.Id.ToString()))
            .ToListAsync();

    // Loads one organisation for the edit form. Null if it does not exist.
    public Task<OrganisationFormViewModel?> GetForEditAsync(int id) =>
        db.CustomerOrganisations.AsNoTracking()
            .Where(o => o.Id == id)
            .Select(o => new OrganisationFormViewModel
            {
                Id = o.Id,
                Name = o.Name,
                ContactEmail = o.ContactEmail,
                Notes = o.Notes,
            })
            .FirstOrDefaultAsync();

    // ---- Create, edit and delete ----

    // Creates a new organisation.
    public async Task<ServiceResult> CreateAsync(OrganisationFormViewModel model)
    {
        // Two organisations cannot have the same name.
        if (await NameTakenAsync(model.Name, exceptId: null))
        {
            return NameTakenError();
        }

        // Build the organisation from the form and add it. Empty notes are stored as null.
        db.CustomerOrganisations.Add(new CustomerOrganisation
        {
            Name = model.Name.Trim(),
            ContactEmail = model.ContactEmail.Trim(),
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
            CreatedAt = DateTime.UtcNow,
        });

        return await SaveAsync();
    }

    // Saves changes to an organisation.
    public async Task<ServiceResult> UpdateAsync(OrganisationFormViewModel model)
    {
        var organisation = await db.CustomerOrganisations.FindAsync(model.Id);
        // It must exist.
        if (organisation is null)
        {
            return ServiceResult.Fail(string.Empty, "This organisation no longer exists.");
        }

        // The new name must not belong to another organisation.
        if (await NameTakenAsync(model.Name, organisation.Id))
        {
            return NameTakenError();
        }

        // Copy the new values from the form.
        organisation.Name = model.Name.Trim();
        organisation.ContactEmail = model.ContactEmail.Trim();
        organisation.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();

        return await SaveAsync();
    }

    // Blocked while users or reviews still point at the organisation, so no customer is left
    // without one and no shared review loses its target.
    public async Task<ServiceResult> DeleteAsync(int id)
    {
        // Load it, with the number of users and reviews it has.
        var organisation = await db.CustomerOrganisations
            .Where(o => o.Id == id)
            .Select(o => new { Entity = o, UserCount = o.Users.Count, ReviewCount = o.RiskReviews.Count })
            .FirstOrDefaultAsync();

        if (organisation is null)
        {
            return ServiceResult.Fail(string.Empty, "This organisation no longer exists.");
        }

        // Still has users: do not delete.
        if (organisation.UserCount > 0)
        {
            return ServiceResult.Fail(string.Empty,
                $"“{organisation.Entity.Name}” cannot be deleted because it still has {Plural(organisation.UserCount, "user")}.");
        }

        // Still has reviews: do not delete.
        if (organisation.ReviewCount > 0)
        {
            return ServiceResult.Fail(string.Empty,
                $"“{organisation.Entity.Name}” cannot be deleted because it still has {Plural(organisation.ReviewCount, "shared review")}.");
        }

        // Nothing depends on it, so it is safe to delete.
        db.CustomerOrganisations.Remove(organisation.Entity);
        return await SaveAsync();
    }

    // ---- Customer privacy (for the customer portal) ----

    // The signed-in customer's organisation, or null for staff and unknown users.
    public async Task<int?> GetOrganisationIdAsync(ClaimsPrincipal principal)
    {
        // Who is logged in?
        var userId = userManager.GetUserId(principal);
        if (userId is null)
        {
            return null;
        }

        // Look up that user's organisation.
        return await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.OrganisationId)
            .FirstOrDefaultAsync();
    }

    // The only reviews a customer in this organisation may see: those shared with it.
    // IMPORTANT: this is the main privacy rule of the project.
    public IQueryable<RiskReview> SharedWith(int organisationId) =>
        db.RiskReviews.Where(r => r.OrganisationId == organisationId && r.SharedAt != null);

    // Call before showing a review to a customer; false means show Access denied.
    public async Task<bool> CanViewReviewAsync(ClaimsPrincipal principal, int reviewId)
    {
        var organisationId = await GetOrganisationIdAsync(principal);
        return organisationId is int id && await SharedWith(id).AnyAsync(r => r.Id == reviewId);
    }

    // ---- Helpers ----

    // Is the name already used? Capital letters make no difference.
    private Task<bool> NameTakenAsync(string name, int? exceptId)
    {
        var normalised = name.Trim().ToLower();
        return db.CustomerOrganisations.AnyAsync(o => o.Id != exceptId && o.Name.ToLower() == normalised);
    }

    // The error shown under the Name field.
    private static ServiceResult NameTakenError() =>
        ServiceResult.Fail(nameof(OrganisationFormViewModel.Name), "An organisation with this name already exists.");

    // "1 user" or "2 users".
    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    // Saves to the database. If it fails, logs it and returns a friendly message.
    private async Task<ServiceResult> SaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return ServiceResult.Success;
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Saving an organisation failed");
            return ServiceResult.Fail(string.Empty, SaveFailedMessage);
        }
    }
}
