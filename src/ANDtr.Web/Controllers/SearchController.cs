// FILE: SearchController.cs (BACK END). Opens the Search page. The search feature is not built yet.
using ANDtr.Web.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Controllers;

// Authorize: only Employees can open this page.
[Authorize(Roles = Roles.Employee)]
public class SearchController : Controller
{
    // Shows Views/Search/Index.cshtml.
    public IActionResult Index()
    {
        return View();
    }
}
