using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EatonvilleDanceStudio.Controllers;

[AllowAnonymous]
public class ContactController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITurnstileValidator _turnstileValidator;

    public ContactController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        ITurnstileValidator turnstileValidator)
    {
        _context = context;
        _userManager = userManager;
        _turnstileValidator = turnstileValidator;
    }


    //POST
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendInquiry(DirectorInquiryViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Honeypot))
        {
            return RedirectToAction(
                "Index",
                "Home",
                fragment: "contact-studio");
        }

        bool turnstileValid = await _turnstileValidator.ValidateAsync(
            model.TurnstileToken,
            SecurityRateLimitConfiguration.GetClientIpAddress(HttpContext),
            HttpContext.RequestAborted);
        if (!turnstileValid)
        {
            TempData["ContactError"] =
                "Please verify your request and try again.";
            return RedirectToAction(
                "Index",
                "Home",
                fragment: "contact-studio");
        }

        if (!ModelState.IsValid)
        {
            TempData["ContactError"] = "Please fill out all required fields and try again.";
            return RedirectToAction("Index", "Home", fragment: "contact-studio");
        }

        IList<ApplicationUser> directors =
            await _userManager.GetUsersInRoleAsync("Director");
        ApplicationUser? director = directors.FirstOrDefault();

        if (director == null)
        {
            TempData["ContactError"] =
                "Unable to send message right now. Please call us.";
            return RedirectToAction(
                "Index",
                "Home",
                fragment: "contact-studio");
        }

        // Use director as SenderId to satisfy the AspNetUsers FK
        // without requiring a schema migration for anonymous guests.
        StudioMessage studioMessage = new StudioMessage
        {
            SenderId = director.Id,
            ReceiverId = director.Id,
            Subject = $"[{model.Topic}] Inquiry from {model.Name}",
            Body = $"Visitor Name: {model.Name}\n" +
                   $"Email: {model.Email}\n" +
                   $"Phone: {model.Phone ?? "N/A"}\n" +
                   $"Topic: {model.Topic}\n\n" +
                   $"Message:\n{model.Message}",
            SentAt = DateTime.Now,
            IsRead = false
        };

        _context.StudioMessages.Add(studioMessage);
        await _context.SaveChangesAsync();

        TempData["ContactSuccess"] =
            "Thanks! Your message has been sent to the Director.";

        return RedirectToAction(
            "Index",
            "Home",
            fragment: "contact-studio");
    }
}
