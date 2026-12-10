// FILE: OrganisationFormViewModel.cs (FORM DATA). The fields of the create / edit organisation form and their checks.
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace ANDtr.Web.Models;

// Create / edit organisation form (A2).
public class OrganisationFormViewModel
{
    // Empty for a new organisation, filled when editing.
    public int? Id { get; set; }

    // Organisation name and its checks.
    [Required(ErrorMessage = "Enter the organisation name.")]
    [StringLength(100)]
    [Display(Name = "Organisation name")]
    public string Name { get; set; } = string.Empty;

    // Contact email and its checks.
    [Required(ErrorMessage = "Enter a contact email.")]
    [StringLength(256)]
    [RegularExpression(ValidationPatterns.Email, ErrorMessage = ValidationPatterns.EmailMessage)]
    [Display(Name = "Contact email")]
    public string ContactEmail { get; set; } = string.Empty;

    // Optional notes.
    [StringLength(500)]
    [Display(Name = "Notes (optional)")]
    public string? Notes { get; set; }

    // Customer users already in this organisation, shown on Edit.
    [ValidateNever]
    public List<UserListItem> Customers { get; set; } = [];

    public bool IsEdit => Id is not null;
}
