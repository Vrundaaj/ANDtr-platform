// FILE: NotificationsController.cs (BACK END). Opens the Notifications page: the signed-in user's own messages.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Controllers;

// Employees are told when a review is reassigned to them (A6). Customers also use this page (C4).
[Authorize(Roles = Roles.Employee + "," + Roles.Customer)]
public class NotificationsController(
    NotificationService notificationService,
    UserManager<ApplicationUser> userManager) : Controller
{
    // Shows Views/Notifications/Index.cshtml with the user's own notifications.
    public async Task<IActionResult> Index()
    {
        return View(await notificationService.ListAsync(userManager.GetUserId(User)!));
    }
}
