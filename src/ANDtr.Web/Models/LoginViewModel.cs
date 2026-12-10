// FILE: LoginViewModel.cs (FORM DATA). The fields of the login form and their checks. Not a database table.
using System.ComponentModel.DataAnnotations;

namespace ANDtr.Web.Models;

public class LoginViewModel
{
    // Email: required, and must look like an email.
    [Required(ErrorMessage = "Enter your email.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    // Password: required, and hidden while typing.
    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    // Remember me: stay logged in after closing the browser (still ends after 30 minutes without activity).
    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    // The page the user wanted before they were asked to log in.
    public string? ReturnUrl { get; set; }
}
