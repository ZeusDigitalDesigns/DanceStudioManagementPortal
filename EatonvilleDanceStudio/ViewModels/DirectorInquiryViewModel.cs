using System.ComponentModel.DataAnnotations;

namespace EatonvilleDanceStudio.ViewModels
{
    /// <summary>
    /// Represents the information submitted through a director inquiry form, including contact details, inquiry topic, and message content.
    /// </summary>
    /// <remarks>
    /// This view model is intended for collecting and validating user-provided inquiry data before it is processed or sent to the studio director.
    /// </remarks>
    public class DirectorInquiryViewModel
    {
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Phone(ErrorMessage = "Enter a valid phone number.")]
        [StringLength(25)]
        public string? Phone { get; set; }

        [Required(ErrorMessage = "Please select a topic.")]
        [StringLength(100)]
        public string Topic { get; set; } = "General Question";

        [Required(ErrorMessage = "Please enter your message.")]
        [StringLength(1000)]
        public string Message { get; set; } = string.Empty;

        public string Honeypot { get; set; } = string.Empty;

        public string TurnstileToken { get; set; } = string.Empty;
    }
}