// FILE: ReviewReassignmentService.cs (BACK END). A6: moves a risk review to another employee, so work is not lost
// when its owner leaves. UsersController calls these methods.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Services;

public sealed class ReviewReassignmentService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    ILogger<ReviewReassignmentService> logger)
{
    // The action name saved in the activity log. It is the name the team agreed for A6, so do not rename it.
    public const string ActivityAction = "Reassigned";

    // ---- Read ----

    // The reviews one user owns, newest first.
    public Task<List<OwnedReviewItem>> GetReviewsOwnedByAsync(string ownerId) =>
        db.RiskReviews.AsNoTracking()
            .Where(r => r.OwnerId == ownerId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new OwnedReviewItem
            {
                Id = r.Id,
                Name = r.Name,
                OrganisationName = r.Organisation != null ? r.Organisation.Name : null,
                NoticeCount = r.ReviewNotices.Count,
                CreatedAt = r.CreatedAt,
            })
            .ToListAsync();

    // Choices for the "Reassign to" dropdown: every active employee except the current owner.
    public async Task<List<SelectListItem>> GetActiveEmployeeOptionsAsync(string exceptUserId)
    {
        var employees = await userManager.GetUsersInRoleAsync(Roles.Employee);
        return employees
            .Where(u => u.IsActive && u.DeletedAt == null && u.Id != exceptUserId)
            .OrderBy(u => u.FullName)
            .Select(u => new SelectListItem($"{u.FullName} ({u.Email})", u.Id))
            .ToList();
    }

    // ---- Reassign ----

    // Moves one review to a new owner. adminId is the admin doing it, for the activity log.
    public async Task<ServiceResult> ReassignAsync(int reviewId, string newOwnerId, string adminId)
    {
        var review = await db.RiskReviews.Include(r => r.Owner).FirstOrDefaultAsync(r => r.Id == reviewId);
        if (review is null)
        {
            return ServiceResult.Fail(string.Empty, "This review no longer exists.");
        }

        var (newOwner, error) = await FindNewOwnerAsync(newOwnerId);
        if (newOwner is null)
        {
            return error!;
        }

        if (review.OwnerId == newOwner.Id)
        {
            return ServiceResult.Fail(string.Empty, $"{newOwner.FullName} already owns this review.");
        }

        Move(review, newOwner, adminId, DateTime.UtcNow);
        return await SaveAsync();
    }

    // Moves every review of one user (usually someone leaving) to a new owner, all in one save.
    public async Task<ServiceResult> ReassignAllAsync(string fromUserId, string newOwnerId, string adminId)
    {
        if (fromUserId == newOwnerId)
        {
            return ServiceResult.Fail(string.Empty, "Pick a different employee to take over.");
        }

        var (newOwner, error) = await FindNewOwnerAsync(newOwnerId);
        if (newOwner is null)
        {
            return error!;
        }

        var reviews = await db.RiskReviews.Include(r => r.Owner).Where(r => r.OwnerId == fromUserId).ToListAsync();
        if (reviews.Count == 0)
        {
            return ServiceResult.Fail(string.Empty, "This user has no reviews to reassign.");
        }

        var now = DateTime.UtcNow;
        foreach (var review in reviews)
        {
            Move(review, newOwner, adminId, now);
        }

        return await SaveAsync();
    }

    // ---- Helpers ----

    // The new owner must exist, not be deleted, be active and be an employee.
    private async Task<(ApplicationUser? User, ServiceResult? Error)> FindNewOwnerAsync(string newOwnerId)
    {
        var user = string.IsNullOrEmpty(newOwnerId) ? null : await userManager.FindByIdAsync(newOwnerId);
        if (user is null || user.DeletedAt is not null)
        {
            return (null, ServiceResult.Fail(string.Empty, "Pick an employee to take over the review."));
        }

        if (!user.IsActive)
        {
            return (null, ServiceResult.Fail(string.Empty, $"{user.FullName} is deactivated. Pick an active employee."));
        }

        if (!await userManager.IsInRoleAsync(user, Roles.Employee))
        {
            return (null, ServiceResult.Fail(string.Empty, "Reviews can only be given to employees."));
        }

        return (user, null);
    }

    // Changes the owner, tells the new owner, and records it in the activity log.
    // Nothing is saved here: the caller saves everything at once, so it all works or none of it does.
    private void Move(RiskReview review, ApplicationUser newOwner, string adminId, DateTime now)
    {
        var previousOwner = review.Owner?.FullName ?? "another employee";
        review.OwnerId = newOwner.Id;

        db.Notifications.Add(new Notification
        {
            UserId = newOwner.Id,
            RiskReviewId = review.Id,
            Message = $"The review “{review.Name}” was reassigned to you from {previousOwner}.",
            CreatedAt = now,
        });

        db.ActivityLogs.Add(new ActivityLog
        {
            UserId = adminId,
            Action = ActivityAction,
            RiskReviewId = review.Id,
            CreatedAt = now,
        });
    }

    // Saves to the database. If it fails, writes it in the log and returns a friendly message.
    private async Task<ServiceResult> SaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return ServiceResult.Success;
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Reassigning a review failed");
            return ServiceResult.Fail(string.Empty, "The review could not be reassigned. Please try again.");
        }
    }
}
