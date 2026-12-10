// FILE: ReviewsController.cs (BACK END). Opens the Reviews page. The review features are not built yet.
using ANDtr.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Controllers;

// Authorize: only Employees can open this page.
[Authorize(Roles = Roles.Employee)]
public class ReviewsController : Controller
{
    // Shows Views/Reviews/Index.cshtml.
    public IActionResult Index()
    {
        return View();
    }
}
