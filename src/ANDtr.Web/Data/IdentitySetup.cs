// FILE: IdentitySetup.cs (SECURITY). The rules for accounts and passwords.
using Microsoft.AspNetCore.Identity;

namespace ANDtr.Web.Data;

public static class IdentitySetup
{
    // Account rules shared by the app and the tests: email is the username, and passwords need
    // at least 8 characters with a digit and an upper-case letter.
    public static void ConfigureOptions(IdentityOptions options)
    {
        // Two users cannot have the same email.
        options.User.RequireUniqueEmail = true;

        // Password rules.
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // Admins create every account, so there is no email confirmation step.
        options.SignIn.RequireConfirmedAccount = false;
    }
}
