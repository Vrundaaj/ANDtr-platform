// FILE: NotificationService.cs (BACK END). Loads a user's own notifications. NotificationsController calls it.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace ANDtr.Web.Services;

// Read-only. ReviewReassignmentService writes the "reassigned to you" notifications (A6).
public sealed class NotificationService(ApplicationDbContext db)
{
    // One user's notifications, newest first. The user id is part of the query, so nobody can see
    // a message meant for someone else.
    public Task<List<Notification>> ListAsync(string userId) =>
        db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .ToListAsync();
}
