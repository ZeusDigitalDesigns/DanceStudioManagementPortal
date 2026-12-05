// Handles the public Evening Yoga details page and inquiry submissions.
// Open to all visitors without login via [AllowAnonymous].
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EatonvilleDanceStudio.Controllers
{
    [AllowAnonymous]
    public class YogaController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITurnstileValidator _turnstileValidator;

        public YogaController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            ITurnstileValidator turnstileValidator)
        {
            _context = context;
            _userManager = userManager;
            _turnstileValidator = turnstileValidator;
        }

        // Displays schedule, pricing, vacancy status, and inquiry form.
        [HttpGet]
        public IActionResult Index()
        {
            YogaInquiryViewModel model = new YogaInquiryViewModel();
            ViewBag.HasVacancies = true;
            return View(model);
        }

        // Validates and saves a visitor inquiry to StudioMessages.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(
            YogaInquiryViewModel model)
        {
            if (!string.IsNullOrWhiteSpace(model.Honeypot))
            {
                return RedirectToAction(nameof(Index));
            }

            bool turnstileValid = await _turnstileValidator.ValidateAsync(
                model.TurnstileToken,
                SecurityRateLimitConfiguration.GetClientIpAddress(HttpContext),
                HttpContext.RequestAborted);
            if (!turnstileValid)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Please verify your request and try again.");
                ViewBag.HasVacancies = true;
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                ViewBag.HasVacancies = true;
                return View(model);
            }

            IList<ApplicationUser> directors =
                await _userManager.GetUsersInRoleAsync("Director");
            ApplicationUser? director = directors.FirstOrDefault();

            if (director == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Unable to route inquiry right now. Try again later.");
                ViewBag.HasVacancies = true;
                return View(model);
            }

            // Use director as SenderId to satisfy the AspNetUsers FK
            // without requiring a schema migration for anonymous guests.
            StudioMessage message = new StudioMessage
            {
                SenderId = director.Id,
                ReceiverId = director.Id,
                Subject = $"Evening Yoga Inquiry from {model.Name}",
                Body = $"Visitor Name: {model.Name}\n" +
                       $"Email: {model.Email}\n" +
                       $"Phone: {model.Phone ?? "N/A"}\n\n" +
                       $"Question:\n{model.Question}",
                SentAt = DateTime.Now,
                IsRead = false
            };

            _context.StudioMessages.Add(message);
            await _context.SaveChangesAsync();

            TempData["YogaSuccess"] =
                "Thanks! Your yoga inquiry has been sent to the Director.";

            return RedirectToAction(nameof(Index));
        }
    }
}