// FILE: AccountController.cs (BACK END). Handles login, logout and the Access denied page.
using ANDtr.Web.Models;
using ANDtr.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace ANDtr.Web.Controllers;

// Login, logout and the Access denied page for every role (A1, A3).
// The three tools in brackets are given to us by ASP.NET: sign-in, user lookup and our user rules.
public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    UserService userService) : Controller
{
    // GET: shows the empty login page. AllowAnonymous means no login is needed to see it.
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        // Already logged in? Then skip the login page and go to their home page.
        if (signInManager.IsSignedIn(User))
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    // POST: runs when the user presses Log in. The anti-forgery check blocks fake forms from other sites.
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        // Empty or badly written fields? Show the form again with the errors.
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // Identity checks the email and password. Too many wrong tries locks the account.
        var result = await signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

        // Password is right: save the login time, then send the user on.
        if (result.Succeeded)
        {
            await userService.RecordLoginAsync(model.Email);

            // HomeController sends each role on to its own home page.
            // Go back to the page they wanted, but only if it is on our own site (blocks redirect attacks).
            return Url.IsLocalUrl(model.ReturnUrl)
                ? LocalRedirect(model.ReturnUrl)
                : RedirectToAction("Index", "Home");
        }

        // Password is wrong: show an error message on the login page.
        ModelState.AddModelError(string.Empty, await FailureMessageAsync(result, model));
        return View(model);
    }

    // POST: logs the user out. Only a logged-in user can call it.
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        // Show the user as offline straight away ("last seen" now), then delete the login cookie.
        await userService.RecordLogoutAsync(userManager.GetUserId(User));
        await signInManager.SignOutAsync();

        // Tells the browser to drop its cached copies of pages, including the back / forward
        // cache, so pressing Back after logging out cannot show a signed-in page (A1-03).
        Response.Headers["Clear-Site-Data"] = "\"cache\"";
        return RedirectToAction(nameof(Login));
    }

    // Shows the page for users who are not allowed to open something.
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // Says the account is deactivated only when the password was right, so a failed login never
    // reveals which emails have accounts.
    private async Task<string> FailureMessageAsync(SignInResult result, LoginViewModel model)
    {
        // The account is locked after too many wrong passwords.
        if (result.IsLockedOut)
        {
            return "Too many failed attempts. Try again in a few minutes.";
        }

        // Identity refused the login: check if this is because the account is deleted or deactivated.
        // A deleted account is also switched off, so "deleted" is checked first to show the real reason.
        if (result.IsNotAllowed)
        {
            var user = await userManager.FindByEmailAsync(model.Email);
            if (user is { IsActive: false } && await userManager.CheckPasswordAsync(user, model.Password))
            {
                return user.DeletedAt is not null
                    ? "Your account has been deleted. Contact your administrator."
                    : "Your account is deactivated. Contact your administrator.";
            }
        }

        // Same message for wrong email and wrong password, so nobody can guess which emails exist.
        return "Invalid email or password.";
    }
}
