// FILE: NotificationsController.cs (BACK END). Opens the Notifications page. The feature is not built yet.
using ANDtr.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Controllers;

// Authorize: only Customers can open this page.
[Authorize(Roles = Roles.Customer)]
public class NotificationsController : Controller
{
    // Shows Views/Notifications/Index.cshtml.
    public IActionResult Index()
    {
        return View();
    }
}
