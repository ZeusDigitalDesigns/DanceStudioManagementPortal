using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EatonvilleDanceStudio.Controllers;

/// <summary>
/// Displays private lesson information and handles parent lesson requests.
/// </summary>
public class PrivateLessonsController(
    ApplicationDbContext databaseContext,
    UserManager<ApplicationUser> userManager,
    INotificationService notificationService,
    ITurnstileValidator turnstileValidator) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        PrivateLessonsViewModel model = await BuildViewModelAsync();
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = "Parent")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitRequest(
        PrivateLessonsViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Honeypot))
        {
            return RedirectToAction(nameof(Index));
        }

        bool turnstileValid = await turnstileValidator.ValidateAsync(
            model.TurnstileToken,
            SecurityRateLimitConfiguration.GetClientIpAddress(HttpContext),
            HttpContext.RequestAborted);
        if (!turnstileValid)
        {
            ModelState.AddModelError(
                string.Empty,
                "Please verify your request and try again.");
            return await ReturnRequestPageAsync(model);
        }

        string? userId = userManager.GetUserId(User);
        ParentProfile? parent = await databaseContext.ParentProfiles
            .FirstOrDefaultAsync(profile => profile.UserId == userId);

        if (parent == null || parent.AccountStatus != "Approved")
        {
            ModelState.AddModelError(
                string.Empty,
                "An approved parent account is required to request a private session.");
            return await ReturnRequestPageAsync(model);
        }

        if (!ModelState.IsValid)
        {
            return await ReturnRequestPageAsync(model);
        }

        Dancer? dancer = await databaseContext.Dancers
            .FirstOrDefaultAsync(candidate =>
                candidate.Id == model.Request.DancerId &&
                candidate.ParentProfileId == parent.Id);
        if (dancer == null)
        {
            ModelState.AddModelError(
                "Request.DancerId",
                "Select a dancer registered to your family account.");
            return await ReturnRequestPageAsync(model);
        }

        ApplicationUser? instructor = await userManager
            .FindByIdAsync(model.Request.InstructorId);
        if (instructor == null ||
            !await userManager.IsInRoleAsync(instructor, "Instructor") ||
            string.IsNullOrWhiteSpace(instructor.PhoneNumber))
        {
            ModelState.AddModelError(
                "Request.InstructorId",
                "Select an instructor who can receive text messages.");
            return await ReturnRequestPageAsync(model);
        }

        string parentName = $"{parent.FirstName} {parent.LastName}".Trim();
        string message =
            $"Private session request from {parentName}.\n" +
            $"Dancer: {dancer.FullName}.\n" +
            $"Reason: {model.Request.Reason.Trim()}";

        await notificationService.SendSmsAsync(
            instructor.PhoneNumber,
            message);

        TempData["SuccessMessage"] =
            $"Your private session request was sent to " +
            $"{GetInstructorName(instructor)}.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ReturnRequestPageAsync(
        PrivateLessonsViewModel submittedModel)
    {
        PrivateLessonsViewModel pageModel = await BuildViewModelAsync();
        pageModel.Request = submittedModel.Request;
        return View(nameof(Index), pageModel);
    }

    private async Task<PrivateLessonsViewModel> BuildViewModelAsync()
    {
        PrivateLessonsViewModel model = new()
        {
            OpenBlocks = await databaseContext.PrivateLessonBlocks
                .Include(block => block.Instructor)
                .Where(block =>
                    !block.IsBooked &&
                    block.Date >= DateTime.Today)
                .OrderBy(block => block.Date)
                .ThenBy(block => block.StartTime)
                .ToListAsync(),
            IsParent = User.IsInRole("Parent"),
            IsAuthenticated = User.Identity?.IsAuthenticated == true
        };

        if (!model.IsParent)
        {
            return model;
        }

        string? userId = userManager.GetUserId(User);
        ParentProfile? parent = await databaseContext.ParentProfiles
            .Include(profile => profile.Dancers)
            .FirstOrDefaultAsync(profile => profile.UserId == userId);

        if (parent == null || parent.AccountStatus != "Approved")
        {
            return model;
        }

        model.IsApprovedParent = true;
        model.DancerOptions = parent.Dancers
            .OrderBy(
                dancer => dancer.FirstName,
                StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(
                dancer => dancer.LastName,
                StringComparer.CurrentCultureIgnoreCase)
            .Select(dancer => new SelectListItem(
                dancer.FullName,
                dancer.Id.ToString()))
            .ToList();

        IList<ApplicationUser> instructors =
            await userManager.GetUsersInRoleAsync("Instructor");
        model.InstructorOptions = instructors
            .Where(instructor =>
                !string.IsNullOrWhiteSpace(instructor.PhoneNumber))
            .OrderBy(
                GetInstructorName,
                StringComparer.CurrentCultureIgnoreCase)
            .Select(instructor => new SelectListItem(
                GetInstructorName(instructor),
                instructor.Id))
            .ToList();

        return model;
    }

    private static string GetInstructorName(ApplicationUser instructor)
    {
        string fullName =
            $"{instructor.FirstName} {instructor.LastName}".Trim();
        return string.IsNullOrWhiteSpace(fullName)
            ? instructor.UserName ?? "Studio Instructor"
            : fullName;
    }
}