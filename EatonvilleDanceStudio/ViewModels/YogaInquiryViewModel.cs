using System.ComponentModel.DataAnnotations;

namespace EatonvilleDanceStudio.ViewModels;

/// <summary>
/// Validates public Evening Yoga inquiry submissions
/// and holds anti-bot honeypot and Turnstile fields.
/// </summary>
public class YogaInquiryViewModel
{
    [Required(ErrorMessage = "Please enter your name.")]
    [StringLength(100, MinimumLength = 2)]
    [Display(Name = "Full Name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter your email.")]
    [EmailAddress(ErrorMessage = "Enter a valid email.")]
    [StringLength(150)]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [StringLength(25)]
    [Display(Name = "Phone Number")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Please enter your question.")]
    [StringLength(1000, MinimumLength = 10)]
    [Display(Name = "Question")]
    public string Question { get; set; } = string.Empty;

    // Hidden honeypot trap: real visitors leave this empty.
    [StringLength(100)]
    public string? Honeypot { get; set; }

    // Token populated by _TurnstileWidget.cshtml.
    public string? TurnstileToken { get; set; }
}