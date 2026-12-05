using System.ComponentModel.DataAnnotations;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace EatonvilleDanceStudio.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ITurnstileValidator turnstileValidator) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string ReturnUrl { get; set; } = "/";

    public class InputModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(100, ErrorMessage =
            "The {0} must be at least {2} characters long.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Confirm password")]
        [Compare(nameof(Password), ErrorMessage =
            "The password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public string Honeypot { get; set; } = string.Empty;

        public string TurnstileToken { get; set; } = string.Empty;
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = Url.IsLocalUrl(returnUrl)
            ? returnUrl!
            : Url.Content("~/");
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        if (!string.IsNullOrWhiteSpace(Input.Honeypot))
        {
            return RedirectToPage("./Register");
        }

        ReturnUrl = Url.IsLocalUrl(returnUrl)
            ? returnUrl!
            : Url.Content("~/");

        bool turnstileValid = await turnstileValidator.ValidateAsync(
            Input.TurnstileToken,
            SecurityRateLimitConfiguration.GetClientIpAddress(HttpContext),
            HttpContext.RequestAborted);
        if (!turnstileValid)
        {
            ModelState.AddModelError(
                string.Empty,
                "Please verify your request and try again.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        ApplicationUser user = new()
        {
            UserName = Input.Email,
            Email = Input.Email,
            FirstName = string.Empty,
            LastName = string.Empty
        };

        IdentityResult result = await userManager.CreateAsync(
            user,
            Input.Password);
        if (result.Succeeded)
        {
            await signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect(ReturnUrl);
        }

        foreach (IdentityError error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return Page();
    }
}