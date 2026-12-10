// FILE: LastSeenMiddleware.cs (BACK END). Runs on every page request and stamps the signed-in user's
// "last seen" time, so the admin Users page can show "Online" or "last seen today at 14:32".
using System.Data.Common;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Services;

public sealed class LastSeenMiddleware(RequestDelegate next)
{
    // Save at most once a minute per user, so busy pages do not write to the database every click.
    private static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(1);

    public async Task InvokeAsync(
        HttpContext context,
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        ILogger<LastSeenMiddleware> logger)
    {
        // Only real pages count (not CSS, JavaScript or images), and only for signed-in users.
        var isPage = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null;
        var userId = context.User.Identity?.IsAuthenticated == true ? userManager.GetUserId(context.User) : null;

        // This runs before the page itself, so Logout can still mark the user offline afterwards.
        if (isPage && userId is not null)
        {
            var now = DateTime.UtcNow;
            var saveIfBefore = now - SaveEvery;
            try
            {
                // One small UPDATE, and only when the stored time is over a minute old or they were offline.
                await db.Users
                    .Where(u => u.Id == userId && (!u.IsOnline || u.LastSeenAt == null || u.LastSeenAt < saveIfBefore))
                    .ExecuteUpdateAsync(set => set
                        .SetProperty(u => u.LastSeenAt, now)
                        .SetProperty(u => u.IsOnline, true));
            }
            catch (DbException ex)
            {
                // A missing "last seen" time must never stop someone using the site.
                logger.LogWarning(ex, "Could not record last seen for {UserId}", userId);
            }
        }

        await next(context);
    }
}
