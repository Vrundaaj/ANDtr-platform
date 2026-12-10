// FILE: ApplicationClaimsPrincipalFactory.cs (BACK END). A "claim" is a piece of information stored in the login cookie.
using System.Security.Claims;
using ANDtr.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace ANDtr.Web.Services;

// Adds the user's full name to their sign-in, so the top bar can greet them by name.
public sealed class ApplicationClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    // The name of our claim.
    public const string FullNameClaim = "full_name";

    // Runs when the user's login information is created.
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        // Add the full name, if the user has one.
        if (!string.IsNullOrWhiteSpace(user.FullName))
        {
            identity.AddClaim(new Claim(FullNameClaim, user.FullName));
        }

        return identity;
    }
}
