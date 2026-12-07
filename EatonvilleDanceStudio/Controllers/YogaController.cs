// Handles the public Evening Yoga details page and inquiries.
// Open to all visitors without login via [AllowAnonymous].
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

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

        // Displays schedule, pricing, vacancies, and form.
        [HttpGet]
        public IActionResult Index()
        {
            YogaInquiryViewModel model =
                new YogaInquiryViewModel();
            ViewBag.HasVacancies = true;
            return View(model);
        }

        /// <summary>
        /// Validates and saves a public yoga inquiry with
        /// honeypot, rate limiting, and Turnstile checks.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("PublicFormPolicy")]
        public async Task<IActionResult> Index(
            YogaInquiryViewModel model)
        {
            // Silently drop bots that fill the hidden field.
            if (!string.IsNullOrWhiteSpace(model.Honeypot))
            {
                return RedirectToAction(nameof(Index));
            }

            // Validate fields before calling Turnstile API.
            if (!ModelState.IsValid)
            {
                ViewBag.HasVacancies = true;
                return View(model);
            }

            string clientIp = SecurityRateLimitConfiguration.GetClientIpAddress(HttpContext);
            bool turnstileValid = await _turnstileValidator
                .ValidateAsync(
                    model.TurnstileToken,
                    clientIp,
                    HttpContext.RequestAborted);

            if (!turnstileValid)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Please verify your request and try again.");
                ViewBag.HasVacancies = true;
                return View(model);
            }

            IList<ApplicationUser> directors =
                await _userManager
                    .GetUsersInRoleAsync("Director");
            ApplicationUser? director =
                directors.FirstOrDefault();

            if (director == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Unable to route inquiry right now. "
                    + "Try again later.");
                ViewBag.HasVacancies = true;
                return View(model);
            }

            // Trim inputs so the Director inbox stays clean.
            string cleanName = model.Name.Trim();
            string cleanEmail = model.Email.Trim();
            string cleanPhone = string.IsNullOrWhiteSpace(
                model.Phone)
                ? "N/A"
                : model.Phone.Trim();
            string cleanQuestion = model.Question.Trim();

            // Use director as SenderId to satisfy AspNetUsers
            // FK without a migration for anonymous visitors.
            StudioMessage message = new StudioMessage
            {
                SenderId = director.Id,
                ReceiverId = director.Id,
                Subject = $"Evening Yoga Inquiry from {cleanName}",
                Body = $"Visitor Name: {cleanName}\n"
                    + $"Email: {cleanEmail}\n"
                    + $"Phone: {cleanPhone}\n\n"
                    + $"Question:\n{cleanQuestion}",
                SentAt = DateTime.Now,
                IsRead = false
            };

            _context.StudioMessages.Add(message);
            await _context.SaveChangesAsync();

            TempData["YogaSuccess"] =
                "Thanks! Your yoga inquiry has been sent "
                + "to the Director.";

            return RedirectToAction(nameof(Index));
        }
    }
}