// FILE: UserService.cs (BACK END). All the rules for user accounts. UsersController calls these methods.
using System.Data.Common;
using System.Linq.Expressions;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Services;

// Create, edit, list and deactivate user accounts (A1, A2, A3).
public sealed class UserService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    ILogger<UserService> logger)
{
    // Number of users shown on one page.
    public const int PageSize = 10;

    // Error messages used in more than one place.
    private const string SaveFailedMessage = "The changes could not be saved. Please try again.";

    private const string DeletedMessage = "This user has been deleted. Restore them from the Deleted list first.";

    // ---- Users list ----

    // Fills in one page of users matching the filters and sort already set on the model.
    public async Task<UserListViewModel> SearchAsync(UserListViewModel filter)
    {
        // Apply the search and filters.
        var query = await FilterAsync(filter);

        // Count the results and keep the page number inside the valid range.
        filter.PageSize = PageSize;
        filter.TotalCount = await query.CountAsync();
        filter.Page = Math.Clamp(filter.Page, 1, filter.TotalPages);
        // Sort, skip the earlier pages and take only this page's users.
        filter.Users = await ToListItems(Sort(query, filter.Sort, filter.Desc)
                .Skip((filter.Page - 1) * PageSize)
                .Take(PageSize))
            .ToListAsync();

        return filter;
    }

    // Every user matching the filters (no paging), for the exported access report.
    public async Task<List<UserListItem>> ListAllAsync(UserListViewModel filter)
    {
        var query = await FilterAsync(filter);
        return await ToListItems(Sort(query, filter.Sort, filter.Desc)).ToListAsync();
    }

    // Headline numbers and chart data for the users overview.
    public async Task<UserStats> GetStatsAsync()
    {
        // LockoutEnd is a DateTimeOffset, which SQLite cannot compare, so the counts run in memory.
        // Deleted users are left out of every number.
        var users = await db.Users.AsNoTracking()
            .Where(u => u.DeletedAt == null)
            .Select(u => new { u.IsActive, u.LastLoginAt, u.LockoutEnd })
            .ToListAsync();
        // The time now, and the cut-off date: no login since the cut-off means the user is "dormant".
        var now = DateTimeOffset.UtcNow;
        var dormantBefore = DateTime.UtcNow.AddDays(-UserStats.DormantAfterDays);

        // Count how many users have each role (for the chart).
        var roleCounts = await db.Roles.AsNoTracking()
            .Select(r => new ChartItem(r.Name!, db.UserRoles.Count(ur => ur.RoleId == r.Id
                && db.Users.Any(u => u.Id == ur.UserId && u.DeletedAt == null))))
            .ToListAsync();

        // Put all the numbers together for the overview.
        return new UserStats
        {
            Total = users.Count,
            Active = users.Count(u => u.IsActive),
            Inactive = users.Count(u => !u.IsActive),
            Locked = users.Count(u => u.LockoutEnd > now),
            Dormant = users.Count(u => u.IsActive && (u.LastLoginAt is null || u.LastLoginAt < dormantBefore)),
            ByRole = [.. new[] { Roles.Admin, Roles.Employee, Roles.Customer }
                .Select(role => roleCounts.FirstOrDefault(c => c.Label == role) ?? new ChartItem(role, 0))],
            CustomersByOrganisation = await db.CustomerOrganisations.AsNoTracking()
                .OrderByDescending(o => o.Users.Count)
                .ThenBy(o => o.Name)
                .Take(6)
                .Select(o => new ChartItem(o.Name, o.Users.Count))
                .ToListAsync(),
        };
    }

    // Customer users in one organisation, for the Edit organisation page.
    public Task<List<UserListItem>> GetOrganisationMembersAsync(int organisationId) =>
        ToListItems(db.Users.AsNoTracking()
                .Where(u => u.OrganisationId == organisationId && u.DeletedAt == null)
                .OrderBy(u => u.FullName))
            .ToListAsync();

    // Loads one user and puts the data in the edit form. Null if there is no such user.
    public async Task<UserFormViewModel?> GetForEditAsync(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return null;
        }

        var roles = await userManager.GetRolesAsync(user);
        return new UserFormViewModel
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            Role = roles.FirstOrDefault() ?? Roles.Employee,
            OrganisationId = user.OrganisationId,
            IsActive = user.IsActive,
        };
    }

    // ---- Create and edit ----

    // Creates a new user.
    public async Task<ServiceResult> CreateAsync(UserFormViewModel model)
    {
        // Check the rules first. A new user must also have a password.
        var errors = await ValidateAsync(model, existingUserId: null);
        if (string.IsNullOrEmpty(model.Password))
        {
            errors.Add(new ServiceError(nameof(model.Password), "Enter a password."));
        }

        // Any mistakes? Stop here and report them.
        if (errors.Count > 0)
        {
            return new ServiceResult(errors);
        }

        // Build the new user from the form. Trim removes extra spaces.
        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            PhoneNumber = CleanPhone(model.PhoneNumber),
            FullName = model.FullName.Trim(),
            OrganisationId = OrganisationFor(model),
            IsActive = model.IsActive,
            CreatedAt = DateTime.UtcNow,
        };

        // Save the user and give them their role, as one unit.
        return await SaveInTransactionAsync(async () =>
        {
            // Identity checks the password rules and stores the password as a hash, never as plain text.
            var result = await userManager.CreateAsync(user, model.Password!);
            if (result.Succeeded)
            {
                result = await userManager.AddToRoleAsync(user, model.Role);
            }

            return FromIdentity(result);
        });
    }

    // currentUserId is the admin making the change; admins cannot lock themselves out.
    // Saves changes to an existing user.
    public async Task<ServiceResult> UpdateAsync(UserFormViewModel model, string currentUserId)
    {
        var user = model.Id is null ? null : await userManager.FindByIdAsync(model.Id);
        // The user must exist.
        if (user is null)
        {
            return ServiceResult.Fail(string.Empty, "This user no longer exists.");
        }

        // A deleted user cannot be edited.
        if (user.DeletedAt is not null)
        {
            return ServiceResult.Fail(string.Empty, DeletedMessage);
        }

        // An admin cannot remove their own admin role or switch off their own account.
        if (user.Id == currentUserId && (model.Role != Roles.Admin || !model.IsActive))
        {
            return ServiceResult.Fail(string.Empty, "You cannot remove your own admin role or deactivate your own account.");
        }

        // Check the other rules (role, email, organisation).
        var errors = await ValidateAsync(model, user.Id);
        if (errors.Count > 0)
        {
            return new ServiceResult(errors);
        }

        // Copy the new values from the form to the user.
        user.FullName = model.FullName.Trim();
        user.Email = model.Email.Trim();
        user.UserName = model.Email.Trim();
        user.PhoneNumber = CleanPhone(model.PhoneNumber);
        user.OrganisationId = OrganisationFor(model);
        user.IsActive = model.IsActive;

        // Save everything as one unit.
        return await SaveInTransactionAsync(async () =>
        {
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return FromIdentity(result);
            }

            // If the role has changed, remove the old role and add the new one.
            var currentRoles = await userManager.GetRolesAsync(user);
            if (!currentRoles.SequenceEqual([model.Role]))
            {
                result = await userManager.RemoveFromRolesAsync(user, currentRoles);
                if (result.Succeeded)
                {
                    result = await userManager.AddToRoleAsync(user, model.Role);
                }

                if (!result.Succeeded)
                {
                    return FromIdentity(result);
                }
            }

            // Change the password only if a new one was typed.
            if (!string.IsNullOrEmpty(model.Password))
            {
                // A reset token lets the admin set a new password without knowing the old one.
                var token = await userManager.GeneratePasswordResetTokenAsync(user);
                result = await userManager.ResetPasswordAsync(user, token, model.Password);
            }

            return FromIdentity(result);
        });
    }

    // ---- Deactivate and reactivate ----

    // Only flips IsActive: the account and its comments and reviews are kept (A3).
    // ApplicationSignInManager signs the user out on their next request.
    // isActive = false switches the account off, true switches it on.
    public async Task<ServiceResult> SetActiveAsync(string id, bool isActive, string currentUserId)
    {
        // Admins cannot deactivate themselves.
        if (id == currentUserId && !isActive)
        {
            return ServiceResult.Fail(string.Empty, "You cannot deactivate your own account.");
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return ServiceResult.Fail(string.Empty, "This user no longer exists.");
        }

        if (user.DeletedAt is not null)
        {
            return ServiceResult.Fail(string.Empty, DeletedMessage);
        }

        // Change the status and save.
        user.IsActive = isActive;
        return await SaveInTransactionAsync(async () => FromIdentity(await userManager.UpdateAsync(user)));
    }

    // ---- Delete and restore ----

    // Moves the account to the Deleted list: hidden from the users list and unable to sign in, but kept
    // with its reviews and comments so it can be restored.
    // This is a "soft delete": the row stays in the database.
    public async Task<ServiceResult> DeleteAsync(string id, string currentUserId)
    {
        // Admins cannot delete themselves.
        if (id == currentUserId)
        {
            return ServiceResult.Fail(string.Empty, "You cannot delete your own account.");
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return ServiceResult.Fail(string.Empty, "This user no longer exists.");
        }

        // Mark as deleted and switch the account off.
        user.DeletedAt = DateTime.UtcNow;
        user.IsActive = false;
        return await SaveInTransactionAsync(async () => FromIdentity(await userManager.UpdateAsync(user)));
    }

    // Brings a deleted account back as an active user.
    public async Task<ServiceResult> RestoreAsync(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return ServiceResult.Fail(string.Empty, "This user no longer exists.");
        }

        // Remove the deleted mark and switch the account on.
        user.DeletedAt = null;
        user.IsActive = true;
        return await SaveInTransactionAsync(async () => FromIdentity(await userManager.UpdateAsync(user)));
    }

    // Clears a lockout caused by too many wrong passwords.
    // An admin does this from the users list.
    public async Task<ServiceResult> UnlockAsync(string id)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null)
        {
            return ServiceResult.Fail(string.Empty, "This user no longer exists.");
        }

        return await SaveInTransactionAsync(async () =>
        {
            // Remove the lock, then set the wrong-password counter back to zero.
            var result = await userManager.SetLockoutEndDateAsync(user, null);
            if (result.Succeeded)
            {
                result = await userManager.ResetAccessFailedCountAsync(user);
            }

            return FromIdentity(result);
        });
    }

    // ---- Login tracking ----

    // Stamps the time of a successful login, shown as "Last login" on the users list.
    public async Task RecordLoginAsync(string email)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return;
        }

        user.LastLoginAt = DateTime.UtcNow;
        try
        {
            await userManager.UpdateAsync(user);
        }
        catch (DbUpdateException ex)
        {
            // A missing timestamp must never stop someone logging in.
            logger.LogWarning(ex, "Could not record the login time for {UserId}", user.Id);
        }
    }

    // Marks the user offline at logout, so admins see "last seen today at ..." at once.
    public async Task RecordLogoutAsync(string? userId)
    {
        if (userId is null)
        {
            return;
        }

        try
        {
            var now = DateTime.UtcNow;
            await db.Users.Where(u => u.Id == userId)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.IsOnline, false).SetProperty(u => u.LastSeenAt, now));
        }
        catch (DbException ex)
        {
            // Logging out must always work, even if this small update fails.
            // ExecuteUpdateAsync throws the database error itself (DbException), not DbUpdateException.
            logger.LogWarning(ex, "Could not record the logout time for {UserId}", userId);
        }
    }

    // ---- Helpers ----

    // Blank phone box means "no phone number"; otherwise remove extra spaces.
    private static string? CleanPhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    // Checks the rules shared by create and edit, and returns a list of mistakes.
    private async Task<List<ServiceError>> ValidateAsync(UserFormViewModel model, string? existingUserId)
    {
        var errors = new List<ServiceError>();

        // The role must be one of our three roles.
        if (!Roles.All.Contains(model.Role))
        {
            errors.Add(new ServiceError(nameof(model.Role), "Pick a valid role."));
        }

        // The email must not belong to another user.
        var existing = await userManager.FindByEmailAsync(model.Email.Trim());
        if (existing is not null && existing.Id != existingUserId)
        {
            errors.Add(new ServiceError(nameof(model.Email), "This email is already used by another account."));
        }

        // Every customer belongs to exactly one organisation (A2).
        if (model.Role == Roles.Customer)
        {
            if (model.OrganisationId is null)
            {
                errors.Add(new ServiceError(nameof(model.OrganisationId), "Pick an organisation for this customer."));
            }
            else if (!await db.CustomerOrganisations.AnyAsync(o => o.Id == model.OrganisationId))
            {
                errors.Add(new ServiceError(nameof(model.OrganisationId), "That organisation no longer exists."));
            }
        }

        return errors;
    }

    // Staff accounts never belong to a customer organisation.
    private static int? OrganisationFor(UserFormViewModel model) =>
        model.Role == Roles.Customer ? model.OrganisationId : null;

    // Runs several Identity calls as one unit, so a failure part-way leaves nothing half-saved.
    private async Task<ServiceResult> SaveInTransactionAsync(Func<Task<ServiceResult>> work)
    {
        // Begin a transaction and save it only if every step worked.
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var result = await work();
            if (result.Succeeded)
            {
                await transaction.CommitAsync();
            }

            return result;
        }
        // Database error: write it in the log and show a friendly message.
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Saving a user failed");
            return ServiceResult.Fail(string.Empty, SaveFailedMessage);
        }
    }

    // Turns Identity's result into our own result type.
    private static ServiceResult FromIdentity(IdentityResult result) =>
        result.Succeeded
            ? ServiceResult.Success
            : new ServiceResult(result.Errors.Select(e => new ServiceError(FieldFor(e.Code), e.Description)).ToList());

    // Decides which form field an Identity error should appear under.
    private static string FieldFor(string identityErrorCode) => identityErrorCode switch
    {
        _ when identityErrorCode.StartsWith("Password") => nameof(UserFormViewModel.Password),
        "DuplicateEmail" or "DuplicateUserName" or "InvalidEmail" or "InvalidUserName" => nameof(UserFormViewModel.Email),
        _ => string.Empty,
    };

    // Builds the database query from the chosen search and filters.
    private async Task<IQueryable<ApplicationUser>> FilterAsync(UserListViewModel filter)
    {
        // Show either deleted users or normal users, never both.
        var query = db.Users.AsNoTracking().Where(u => (u.DeletedAt != null) == filter.Deleted);

        // Search box: part of the name or the email.
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = $"%{filter.Search.Trim()}%";
            query = query.Where(u => EF.Functions.Like(u.FullName, pattern) || EF.Functions.Like(u.Email!, pattern));
        }

        // Role filter.
        if (!string.IsNullOrEmpty(filter.Role))
        {
            query = query.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id
                && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == filter.Role)));
        }

        // Active / inactive filter.
        if (filter.IsActive is bool isActive)
        {
            query = query.Where(u => u.IsActive == isActive);
        }

        // Organisation filter. We also get its name to show on the page.
        if (filter.OrganisationId is int organisationId)
        {
            query = query.Where(u => u.OrganisationId == organisationId);
            filter.OrganisationName = await db.CustomerOrganisations
                .Where(o => o.Id == organisationId)
                .Select(o => o.Name)
                .FirstOrDefaultAsync();
        }

        return query;
    }

    // Orders by the chosen column, then by name so equal rows keep a stable order.
    private IQueryable<ApplicationUser> Sort(IQueryable<ApplicationUser> query, string? sort, bool desc)
    {
        // Small helper: sort up or down by the given column.
        IOrderedQueryable<ApplicationUser> By<TKey>(Expression<Func<ApplicationUser, TKey>> key) =>
            desc ? query.OrderByDescending(key) : query.OrderBy(key);

        // Choose the column to sort by. The default is the name.
        var ordered = sort switch
        {
            UserSort.Email => By(u => u.Email),
            UserSort.Role => By(u => db.UserRoles
                .Where(ur => ur.UserId == u.Id)
                .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                .FirstOrDefault()),
            UserSort.Organisation => By(u => u.Organisation != null ? u.Organisation.Name : null),
            UserSort.Status => By(u => u.IsActive),
            UserSort.LastLogin => By(u => u.LastLoginAt),
            // Users never seen since "last seen" was added fall back to their last login.
            UserSort.LastSeen => By(u => u.LastSeenAt ?? u.LastLoginAt),
            _ => By(u => u.FullName),
        };

        return ordered.ThenBy(u => u.FullName).ThenBy(u => u.Email);
    }

    // Picks only the columns the list needs, so password hashes are never loaded.
    private IQueryable<UserListItem> ToListItems(IQueryable<ApplicationUser> users) =>
        users.Select(u => new UserListItem
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email ?? string.Empty,
            Role = db.UserRoles
                .Where(ur => ur.UserId == u.Id)
                .Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                .FirstOrDefault(),
            Organisation = u.Organisation != null ? u.Organisation.Name : null,
            IsActive = u.IsActive,
            LastLoginAt = u.LastLoginAt,
            LastSeenAt = u.LastSeenAt,
            IsOnline = u.IsOnline,
            LockoutEnd = u.LockoutEnd,
            DeletedAt = u.DeletedAt,
        });
}
