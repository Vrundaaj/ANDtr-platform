// FILE: UsersController.cs (BACK END). Admin actions for user accounts. Rules are in UserService.
using ANDtr.Web.Data;
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ANDtr.Web.Areas.Admin.Controllers;

// Admin users: overview, list, create, edit (A1), deactivate / reactivate (A3), delete / restore, unlock and export.
[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class UsersController(
    UserService userService,
    OrganisationService organisationService,
    AccessReportService accessReportService,
    ReviewReassignmentService reassignmentService,
    UserManager<ApplicationUser> userManager,
    ILogger<UsersController> logger) : Controller
{
    // The file type that tells the browser a download is an Excel file.
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    // Shows the users list with search, filters, paging and statistics.
    public async Task<IActionResult> Index(UserListViewModel filter)
    {
        var model = await userService.SearchAsync(filter);
        model.Stats = await userService.GetStatsAsync();
        return View(model);
    }

    // ---- Create ----

    // role and organisationId pre-fill the form, e.g. from "Add a customer user" on an organisation.
    // GET: shows an empty new user form.
    public async Task<IActionResult> Create(string? role, int? organisationId)
    {
        // Choose the starting role. If the role in the URL is not real, use Employee.
        var model = new UserFormViewModel
        {
            Role = Roles.All.Contains(role) ? role! : Roles.Employee,
            OrganisationId = organisationId,
        };

        return await FormViewAsync(model);
    }

    // POST: saves the new user.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel model)
    {
        model.Id = null;
        // Form has mistakes: show it again with the errors.
        if (!ModelState.IsValid)
        {
            return await FormViewAsync(model);
        }

        // Ask the service to check the rules and save.
        var result = await userService.CreateAsync(model);
        // A rule failed (for example the email is taken): show the error on the form.
        if (!result.Succeeded)
        {
            result.CopyTo(ModelState);
            return await FormViewAsync(model);
        }

        // Saved: show a success message and go back to the list.
        TempData["Success"] = $"User “{model.FullName}” was created.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Edit ----

    // GET: loads a user into the form. Shows "not found" if the user does not exist.
    public async Task<IActionResult> Edit(string id)
    {
        var model = await userService.GetForEditAsync(id);
        return model is null ? NotFound() : await FormViewAsync(model);
    }

    // POST: saves the changes. The id comes from the URL.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserFormViewModel model)
    {
        model.Id = id;
        // Form has mistakes: show it again with the errors.
        if (!ModelState.IsValid)
        {
            return await FormViewAsync(model);
        }

        // We also pass the current admin's id, so they cannot remove their own access.
        var result = await userService.UpdateAsync(model, userManager.GetUserId(User)!);
        // A rule failed: show the error on the form.
        if (!result.Succeeded)
        {
            result.CopyTo(ModelState);
            return await FormViewAsync(model);
        }

        // Saved: show a success message and go back to the list.
        TempData["Success"] = $"User “{model.FullName}” was updated.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Deactivate / reactivate / unlock ----

    // Switches an account off. The user can no longer log in.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Deactivate(string id) =>
        ChangeAccountAsync(id, "deactivated", () => userService.SetActiveAsync(id, isActive: false, userManager.GetUserId(User)!));

    // Switches an account back on.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reactivate(string id) =>
        ChangeAccountAsync(id, "reactivated", () => userService.SetActiveAsync(id, isActive: true, userManager.GetUserId(User)!));

    // Moves a user to the Deleted list (the data is kept).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Delete(string id) =>
        ChangeAccountAsync(id, "deleted", () => userService.DeleteAsync(id, userManager.GetUserId(User)!));

    // Brings a deleted user back.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Restore(string id) =>
        ChangeAccountAsync(id, "restored", () => userService.RestoreAsync(id));

    // Unlocks an account that had too many wrong passwords.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Unlock(string id) =>
        ChangeAccountAsync(id, "unlocked", () => userService.UnlockAsync(id));

    // ---- Export the access report ----

    // ---- Reassign reviews (A6) ----

    // GET /Admin/Users/Reviews/{id}: the reviews this user owns, with forms to give them to another employee.
    public async Task<IActionResult> Reviews(string id)
    {
        var user = await userService.GetForEditAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        return View(new ReviewReassignmentViewModel
        {
            UserId = id,
            FullName = user.FullName,
            Email = user.Email,
            IsActive = user.IsActive,
            Reviews = await reassignmentService.GetReviewsOwnedByAsync(id),
            EmployeeOptions = await reassignmentService.GetActiveEmployeeOptionsAsync(id),
        });
    }

    // POST: gives one review to the chosen employee, then shows the same page again with a message.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReassignReview(string id, int reviewId, string? newOwnerId)
    {
        var result = await reassignmentService.ReassignAsync(reviewId, newOwnerId ?? string.Empty, userManager.GetUserId(User)!);
        ShowResult(result, "The review was reassigned. The new owner has been notified.");
        return RedirectToAction(nameof(Reviews), new { id });
    }

    // POST: gives all of this user's reviews to the chosen employee at once.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReassignAllReviews(string id, string? newOwnerId)
    {
        var result = await reassignmentService.ReassignAllAsync(id, newOwnerId ?? string.Empty, userManager.GetUserId(User)!);
        ShowResult(result, "All reviews were reassigned. The new owner has been notified.");
        return RedirectToAction(nameof(Reviews), new { id });
    }

    // Downloads the users list as an Excel file.
    public Task<IActionResult> ExportExcel(UserListViewModel filter) =>
        ExportAsync(filter, accessReportService.BuildExcel, ExcelContentType, "xlsx");

    // Downloads the users list as a PDF file.
    public Task<IActionResult> ExportPdf(UserListViewModel filter) =>
        ExportAsync(filter, accessReportService.BuildPdf, "application/pdf", "pdf");

    // ---- Helpers ----

    // Shared by the five actions above, so the same code is not written five times.
    private async Task<IActionResult> ChangeAccountAsync(string id, string pastTense, Func<Task<ServiceResult>> change)
    {
        var user = await userService.GetForEditAsync(id);
        if (user is null)
        {
            return NotFound();
        }

        // Run the change that was passed in, then keep a success or error message.
        var result = await change();
        if (result.Succeeded)
        {
            TempData["Success"] = $"User “{user.FullName}” was {pastTense}.";
        }
        else
        {
            TempData["Error"] = result.Errors[0].Message;
        }

        return RedirectToAction(nameof(Index));
    }

    // Builds the report for the current filters and returns it as a download.
    private async Task<IActionResult> ExportAsync(
        UserListViewModel filter, Func<AccessReport, byte[]> build, string contentType, string extension)
    {
        // Collect the data, build the file and send it to the browser.
        try
        {
            var report = new AccessReport
            {
                GeneratedAt = DateTime.UtcNow,
                GeneratedBy = User.Identity?.Name ?? "Admin",
                Users = await userService.ListAllAsync(filter),
                Stats = await userService.GetStatsAsync(),
            };
            report.Filters = filter.DescribeFilters();

            return File(build(report), contentType, $"user-access-report-{report.GeneratedAt:yyyy-MM-dd}.{extension}");
        }
        // Something went wrong: write it in the log and show a friendly error.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Building the {Extension} access report failed", extension);
            TempData["Error"] = "The report could not be created. Please try again.";
            return RedirectToAction(nameof(Index));
        }
    }

    // Keeps a success or error message for the next page.
    private void ShowResult(ServiceResult result, string successMessage)
    {
        if (result.Succeeded)
        {
            TempData["Success"] = successMessage;
        }
        else
        {
            TempData["Error"] = result.Errors[0].Message;
        }
    }

    // Fills the organisation dropdown, then shows the Create or Edit page.
    private async Task<IActionResult> FormViewAsync(UserFormViewModel model)
    {
        model.OrganisationOptions = await organisationService.GetOptionsAsync();
        return View(model.IsEdit ? nameof(Edit) : nameof(Create), model);
    }
}
