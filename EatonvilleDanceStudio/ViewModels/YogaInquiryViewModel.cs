using System.ComponentModel.DataAnnotations;

namespace EatonvilleDanceStudio.ViewModels;

/// <summary>
/// Represents the data submitted by a user when making an inquiry about yoga classes or services.
/// </summary>
/// <remarks>
/// This view model is intended for collecting contact information and a question from a prospective or current participant.
/// Validation attributes on the model enforce required fields, length limits, and formatting rules for email and phone values.
/// </remarks>
public class YogaInquiryViewModel
{
    [Required(ErrorMessage = "Please enter your name")]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your email")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address")]
    [StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Please enter a valid phone number")]
    [StringLength(25)]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Please enter your question")]
    [StringLength(1000)]
    public string Question { get; set; } = string.Empty;

    public string Honeypot { get; set; } = string.Empty;

    public string TurnstileToken { get; set; } = string.Empty;
}