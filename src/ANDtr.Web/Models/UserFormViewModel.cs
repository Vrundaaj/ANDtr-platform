// FILE: UserFormViewModel.cs (FORM DATA). The fields of the create / edit user form and their checks.
using System.ComponentModel.DataAnnotations;
using ANDtr.Web.Data;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ANDtr.Web.Models;

// Create / edit user form (A1, A2, A3).
public class UserFormViewModel
{
    // Empty for a new user, filled when editing.
    public string? Id { get; set; }

    // Name: required, 100 characters at most.
    [Required(ErrorMessage = "Enter the user's full name.")]
    [StringLength(100)]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    // Email: required, and must match our email pattern.
    [Required(ErrorMessage = "Enter an email address.")]
    [StringLength(256)]
    [RegularExpression(ValidationPatterns.Email, ErrorMessage = ValidationPatterns.EmailMessage)]
    public string Email { get; set; } = string.Empty;

    // Phone: optional contact number, shown in the profile popup in the top bar.
    [StringLength(20)]
    [RegularExpression(ValidationPatterns.Phone, ErrorMessage = ValidationPatterns.PhoneMessage)]
    [Display(Name = "Phone number")]
    public string? PhoneNumber { get; set; }

    // Required when creating; on edit, blank keeps the current password.
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    // Must be the same as the password.
    [DataType(DataType.Password)]
    [Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string? ConfirmPassword { get; set; }

    // Role: required. Employee is chosen at first.
    [Required(ErrorMessage = "Pick a role.")]
    public string Role { get; set; } = Roles.Employee;

    // Organisation, for customers only.
    [Display(Name = "Organisation")]
    public int? OrganisationId { get; set; }

    // Can this user log in?
    [Display(Name = "Account active")]
    public bool IsActive { get; set; } = true;

    // Choices for the organisation dropdown. Not typed by the user, so not checked.
    [ValidateNever]
    public List<SelectListItem> OrganisationOptions { get; set; } = [];

    // True when editing, false when creating.
    public bool IsEdit => Id is not null;
}
