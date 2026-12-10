// FILE: HomeController.cs (BACK END). Sends each user to the right home page for their role.
using System.Diagnostics;
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Controllers;

public class HomeController : Controller
{
    // Runs when the user opens "/" or has just logged in.
    public IActionResult Index()
    {
        // Employees go to the Search page.
        if (User.IsInRole(Roles.Employee))
        {
            return RedirectToAction("Index", "Search");
        }

        // Customers go to their Shared reviews page.
        if (User.IsInRole(Roles.Customer))
        {
            return RedirectToAction("Index", "SharedReviews");
        }

        // Admins go to the Users page in the Admin area.
        if (User.IsInRole(Roles.Admin))
        {
            return RedirectToAction("Index", "Users", new { area = "Admin" });
        }

        // Not logged in: go to the login page.
        return RedirectToAction("Login", "Account");
    }

    // Shows the error page, with an ID that helps find the problem. It is never cached.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
