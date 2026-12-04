using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.ViewModels;

namespace EatonvilleDanceStudio.Controllers;

[Authorize]
public class ClassController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    : Controller
{
    // GET: Class
    /// <summary>
    /// Displays the public class catalog for all visitors and loads household dancers
    /// for signed-in, Director-approved parent accounts.
    /// </summary>
    /// <returns>An IActionResult rendering the class catalog view.</returns>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        (List<Dancer> myDancers, bool isApprovedParent) = await ResolveParentEnrollmentContextAsync();

        // Include the Instructor and sort the classes for the catalog
        List<DanceClass> classes = await context.DanceClasses
            .Include(c => c.Instructor)
            .OrderBy(c => c.ClassName)
            .ToListAsync();

        List<DanceClass> competitionClasses = classes
            .Where(IsCompetitionTeamClass)
            .ToList();
        int[] dancerIds = myDancers.Select(dancer => dancer.Id).ToArray();
        int[] competitionClassIds = competitionClasses
            .Select(danceClass => danceClass.Id)
            .ToArray();
        bool isCompetitionTeamMember =
            isApprovedParent &&
            dancerIds.Length > 0 &&
            competitionClassIds.Length > 0 &&
            await context.Enrollments.AnyAsync(enrollment =>
                dancerIds.Contains(enrollment.DancerId) &&
                competitionClassIds.Contains(enrollment.DanceClassId) &&
                enrollment.Status == "Enrolled");
        bool showCompetitionClasses =
            isCompetitionTeamMember ||
            (User.Identity?.IsAuthenticated == true &&
             !User.IsInRole("Parent"));

        ClassBrowseViewModel viewModel = new ClassBrowseViewModel
        {
            AvailableClasses = classes,
            MyDancers = myDancers,
            RecreationalClasses = classes
                .Where(danceClass => !IsCompetitionTeamClass(danceClass))
                .ToList(),
            CompetitionClasses = showCompetitionClasses
                ? competitionClasses
                : new List<DanceClass>(),
            ShowCompetitionTeamPromotion =
                User.Identity?.IsAuthenticated != true,
            IsCompetitionTeamMember = isCompetitionTeamMember,
            IsApprovedParent = isApprovedParent
        };

        return View(viewModel);
    }

    // GET: Class/Details/5
    /// <summary>
    /// Displays public details for a specific dance class, including schedule, age range,
    /// instructor, and enrollment context for signed-in approved parents.
    /// </summary>
    /// <param name="id">The unique identifier of the dance class.</param>
    /// <returns>The class details view, or NotFound if the class does not exist.</returns>
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        DanceClass? danceClass = await context.DanceClasses
            .Include(c => c.Instructor)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (danceClass == null)
        {
            return NotFound();
        }

        (List<Dancer> myDancers, bool isApprovedParent) = await ResolveParentEnrollmentContextAsync();
        bool isCompetitionTeamClass = IsCompetitionTeamClass(danceClass);
        bool canViewCompetitionClass =
            User.IsInRole("Director") || User.IsInRole("Instructor");
        if (isCompetitionTeamClass &&
            User.IsInRole("Parent") &&
            await IsCompetitionTeamMemberAsync(myDancers, isApprovedParent))
        {
            canViewCompetitionClass = true;
        }

        if (isCompetitionTeamClass && !canViewCompetitionClass)
        {
            return NotFound();
        }

        ClassDetailsViewModel viewModel = new ClassDetailsViewModel
        {
            DanceClass = danceClass,
            MyDancers = myDancers,
            IsApprovedParent = isApprovedParent
        };

        return View(viewModel);
    }

    private async Task<bool> IsCompetitionTeamMemberAsync(
        List<Dancer> dancers,
        bool isApprovedParent)
    {
        if (!isApprovedParent || dancers.Count == 0)
        {
            return false;
        }

        int[] dancerIds = dancers.Select(dancer => dancer.Id).ToArray();
        int[] competitionClassIds = await context.DanceClasses
            .Where(danceClass =>
                danceClass.Description != null &&
                danceClass.Description.Contains("Competition team class"))
            .Select(danceClass => danceClass.Id)
            .ToArrayAsync();
        if (competitionClassIds.Length == 0)
        {
            return false;
        }

        return await context.Enrollments.AnyAsync(enrollment =>
            enrollment.Status == "Enrolled" &&
            dancerIds.Contains(enrollment.DancerId) &&
            competitionClassIds.Contains(enrollment.DanceClassId));
    }

    private static bool IsCompetitionTeamClass(DanceClass danceClass)
    {
        return danceClass.Description?.Contains(
            "Competition team class",
            StringComparison.OrdinalIgnoreCase) == true;
    }

    private async Task<(List<Dancer> MyDancers, bool IsApprovedParent)> ResolveParentEnrollmentContextAsync()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return (new List<Dancer>(), false);
        }

        bool isStaffOrDancer = User.IsInRole("Director")
                               || User.IsInRole("Instructor")
                               || User.IsInRole("Dancer");

        if (isStaffOrDancer || !User.IsInRole("Parent"))
        {
            return (new List<Dancer>(), false);
        }

        string? userId = userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
        {
            return (new List<Dancer>(), false);
        }

        ParentProfile? parentProfile = await context.ParentProfiles
            .Include(p => p.Dancers)
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (parentProfile?.AccountStatus == "Approved")
        {
            return (parentProfile.Dancers.ToList(), true);
        }

        return (new List<Dancer>(), false);
    }

    // POST
    /// <summary>
    /// Enrolls a dancer into a specified dance class.
    /// Validates the user's permissions, account status,
    /// and class capacity before proceeding with the enrollment.
    /// </summary>
    /// <param name="classId">The unique identifier of the dance class to enroll in.</param>
    /// <param name="dancerId">The unique identifier of the dancer to be enrolled.</param>
    /// <returns>An IActionResult that redirects to the index page with a success or error message,
    /// or an error response if the operation fails validation checks or encounters an issue.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int classId, int dancerId)
    {
        var userId = userManager.GetUserId(User);

        var parentProfile = await context.ParentProfiles
            .Include(p => p.Dancers)
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (parentProfile == null || !parentProfile.Dancers.Any(d => d.Id == dancerId))
        {
            return Unauthorized("You do not have permission to enroll this dancer.");
        }

        if (parentProfile.AccountStatus != "Approved")
        {
            return Unauthorized(
                "Your account must be approved by the studio director before you can enroll in classes.");
        }

        // Start a strict transaction to prevent concurrent race conditions
        await using var transaction =
            await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        try
        {
            // 1. Prevent Double Enrollment
            var alreadyEnrolled = await context.Enrollments
                .AnyAsync(e => e.DanceClassId == classId && e.DancerId == dancerId);

            if (alreadyEnrolled)
            {
                TempData["ErrorMessage"] = "Dancer is already enrolled or waitlisted in this class.";
                return RedirectToAction(nameof(Index));
            }

            // 2. Load the Class to check Capacity
            var danceClass = await context.DanceClasses
                .Include(c => c.Enrollments)
                .FirstOrDefaultAsync(c => c.Id == classId);

            if (danceClass == null) return NotFound("Class not found.");

            bool isCompClass = danceClass.IsCompClass || danceClass.IsCompetitionTeam;

            Dancer? selectedDancer = parentProfile.Dancers.FirstOrDefault(d => d.Id == dancerId);

            if (isCompClass && selectedDancer?.IsCompetitionTeamInvited != true)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Competition team placement is invite-only.";

                return RedirectToAction(nameof(Index));
            }

            // 3. Enforce Capacity & Assign Status
            var currentActiveEnrollments = danceClass.Enrollments.Count(e => e.Status == "Enrolled");
            var enrollmentStatus = currentActiveEnrollments >= danceClass.Capacity ? "Waitlisted" : "Enrolled";

            // 4. Create the Enrollment
            var enrollment = new Enrollment
            {
                DanceClassId = classId,
                DancerId = dancerId,
                Status = enrollmentStatus
            };

            context.Enrollments.Add(enrollment);
            await context.SaveChangesAsync();

            // 5. Lock it in
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = enrollmentStatus == "Enrolled"
                ? "Successfully enrolled in class!"
                : "Class is full. Dancer has been added to the waitlist.";
        }
        catch (Exception)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "An error occurred while processing your enrollment. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }
}