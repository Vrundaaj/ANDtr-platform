// FILE: ActivityLogController.cs (BACK END). Opens the admin Activity log page. The feature is not built yet.
using ANDtr.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Areas.Admin.Controllers;

// Area = the page is under /Admin. Authorize = only Admins can open it.
[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class ActivityLogController : Controller
{
    // Shows the Activity log page.
    public IActionResult Index()
    {
        return View();
    }
}
