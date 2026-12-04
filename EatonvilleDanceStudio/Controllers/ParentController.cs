using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe;

namespace EatonvilleDanceStudio.Controllers;

/// <summary>
/// ParentController handles interactions related to parental user functionality within the application.
/// This includes retrieving and managing parent profiles, associated dancers, and their enrollments.
/// </summary>

[Authorize(Roles = "Parent")]
public class ParentController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    : Controller
{
    // GET: /Parent/Dashboard
    /// <summary>
    /// Displays the main parent dashboard including financial balances, linked dancers,
    /// and an aggregated weekly class schedule.
    /// </summary>
    public async Task<IActionResult> Dashboard()
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        // Fetch the Parent Profile
        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Parent profile not found. Please contact the studio.");
        }

        bool hasSignedWaiver = await context.LegalWaivers
            .AnyAsync(w => w.ParentProfileId == profile.Id && w.Season == "2026-2027");

        if (!hasSignedWaiver)
        {
            // Force them to sign page immediately
            return RedirectToAction("SignWaiver");
        }

        // Fetch all Dancers belonging to this household
        List<Dancer> dancers = await context.Dancers
            .Where(d => d.ParentProfileId == profile.Id)
            .ToListAsync();

        List<int> dancerIds = dancers.Select(d => d.Id).ToList();

        // Consolidate the weekly schedule across all linked dancers
        List<Enrollment> enrolledClasses = await context.Enrollments
            .Include(e => e.DanceClass)
            .Include(e => e.Dancer)
            .Where(e => dancerIds.Contains(e.DancerId))
            .OrderBy(e => e.DanceClass.DayOfWeek)
            .ToListAsync();

        // Calculate Financials based on LedgerEntry schema
        List<LedgerEntry> allEntries = await context.LedgerEntries
            .Where(l => l.ParentId == userId)          // Links via ApplicationUser ID
            .OrderByDescending(l => l.TransactionDate) // Uses TransactionDate
            .ToListAsync();

        // Charges are positive amounts, Payments are negative amounts
        List<LedgerEntry> recentCharges = allEntries.Where(l => l.Amount > 0).Take(5).ToList();
        List<LedgerEntry> recentPayments = allEntries.Where(l => l.Amount < 0).Take(5).ToList();

        // Since payments are already negative, we just sum everything together to get the outstanding balance!
        decimal calculatedBalance = allEntries.Sum(l => l.Amount);

        // Fetch Direct Messages & Studio Blasts for this Parent
        List<StudioMessage> messages = await context.StudioMessages
            .Include(m => m.Sender) // <-- ADD THIS LINE!
            .Where(m => m.ReceiverId == userId || m.ReceiverId == null)
            .OrderByDescending(m => m.SentAt)
            .Take(5)
            .ToListAsync();

        List<CostumeOrder> costumeOrders = await context.CostumeOrders
            .Include(c => c.Dancer)
            .Include(c => c.DanceClass)
            .Where(c => dancerIds.Contains(c.DancerId))
            .OrderBy(c => c.Dancer!.FirstName)
            .ThenBy(c => c.DanceClass!.ClassName)
            .ToListAsync();

        // Build the ViewModel (Only declared once)
        ParentDashboardViewModel viewModel = new ParentDashboardViewModel
        {
            Profile = profile,
            Dancers = dancers,
            EnrolledClasses = enrolledClasses,
            CurrentBalance = calculatedBalance,
            RecentCharges = recentCharges,
            RecentPayments = recentPayments,
            Messages = messages,
            CostumeOrders = costumeOrders,
        };

        viewModel.CompTeamCongratsMessage = ConsumeFreshLoginCompCongrats(dancers);

        return View(viewModel);
    }

    // POST: /Parent/SendMessage
    /// <summary>
    /// Sends a message from the currently logged-in parent to the specified recipient.
    /// The message includes a subject, body content, and metadata such as sender and timestamp.
    /// </summary>
    /// <param name="receiverId">The unique identifier of the user receiving the message.</param>
    /// <param name="subject">The subject line of the message. Prefixed with "Re:" if not already present.</param>
    /// <param name="body">The content of the message body. Cannot be empty or whitespace.</param>
    /// <returns>Redirects to the "Dashboard" view. Displays a success message if the operation is successful, or an error message if the body is invalid.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendMessage(
        string receiverId,
        string subject,
        string body)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        if (!string.IsNullOrWhiteSpace(receiverId) &&
            !string.IsNullOrWhiteSpace(body))
        {
            StudioMessage reply = new StudioMessage
            {
                SenderId = userId,
                ReceiverId = receiverId,
                Subject = subject.StartsWith("Re:")
                    ? subject : "Re: " + subject,
                Body = body,
                SentAt = DateTime.Now,
                IsRead = false
            };

            context.StudioMessages.Add(reply);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Message sent successfully!";
        }
        else
        {
            TempData["ErrorMessage"] = "Message body cannot be empty.";
        }

        return RedirectToAction(nameof(Dashboard));
    }

    // GET: /Parent/Board/{id}
    /// <summary>
    /// Displays the class board for a specific dance class, allowing parents to
    /// view related announcements.
    /// Ensures that the authenticated parent has a dancer enrolled in the
    /// selected class before granting access.
    /// </summary>
    public async Task<IActionResult> Board(int id)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        // Fetch the Parent Profile first to get the integer ID
        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            TempData["ErrorMessage"] = "Parent profile not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        // Security check: Verify the parent has a dancer in this class
        // Now we compare the integer ParentProfileId to our profile.Id
        bool isEnrolled = await context.Enrollments
            .Include(e => e.Dancer)
            .AnyAsync(e => e.DanceClassId == id &&
                           e.Dancer != null &&
                           e.Dancer.ParentProfileId == profile.Id);

        if (!isEnrolled)
        {
            TempData["ErrorMessage"] = "You do not have access to this board.";
            return RedirectToAction(nameof(Dashboard));
        }

        DanceClass? danceClass = await context.DanceClasses
            .FirstOrDefaultAsync(c => c.Id == id);

        if (danceClass == null) return NotFound();

        List<ClassAnnouncement> announcements = await context
            .ClassAnnouncements
            .Where(a => a.DanceClassId == id)
            .OrderByDescending(a => a.DatePosted)
            .ToListAsync();

        ParentClassBoardViewModel viewModel = new ParentClassBoardViewModel
        {
            DanceClass = danceClass,
            Announcements = announcements
        };

        return View(viewModel);
    }

    // GET: /Parent/AddDancer
    /// <summary>
    /// Renders the form for adding a new dancer to the parent's profile.
    /// </summary>
    public IActionResult AddDancer()
    {
        return View(new AddDancerViewModel { FirstName = "", LastName = "" });
    }

    // POST: /Parent/AddDancer
    /// <summary>
    /// Adds a new dancer associated with the authenticated parent's profile.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDancer(AddDancerViewModel input)
    {
        var userId = userManager.GetUserId(User);
        var parentProfile = await context.ParentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);

        if (parentProfile == null) return NotFound();

        if (ModelState.IsValid)
        {
            var newDancer = new Dancer
            {
                FirstName = input.FirstName,
                LastName = input.LastName,
                DateOfBirth = input.DateOfBirth,
                SkillLevel = input.SkillLevel,
                ParentProfileId = parentProfile.Id,
                PhotoApprovalStatus = "None",
                ProfilePhotoPath = null,
                MedicalAlerts = input.MedicalAlerts
            };

            context.Dancers.Add(newDancer);
            await context.SaveChangesAsync();
            return RedirectToAction(nameof(Dashboard));
        }

        return View(input);
    }

    // GET: /Parent/SignWaiver
    /// <summary>
    /// Displays the legal waiver signing form for the current parent with a preconfigured season and waiver type.
    /// </summary>
    /// <returns>
    /// A view containing the initialized legal waiver, or an error result if the parent account or profile cannot be found.
    /// </returns>
    [HttpGet]
    public async Task<IActionResult> SignWaiver()
    {
        ApplicationUser? user = await userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == user.Id);

        if (profile == null) return NotFound("Parent profile not found.");

        LegalWaiver newWaiver = new LegalWaiver
        {
            ParentProfileId = profile.Id,
            Season = "2026-2027",
            WaiverType = "Master Liability, Medical & Photo Release"
        };

        return View(newWaiver);
    }

    // POST: /Parent/SignWaiver
    /// <summary>
    /// Processes a submitted legal waiver, records the signing date and client IP address,
    /// saves the waiver, and redirects the parent to the dashboard when valid.
    /// </summary>
    /// <param name="model">The legal waiver information submitted by the parent.</param>
    /// <returns>The dashboard redirect after a successful submission, or the waiver view with validation errors.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SignWaiver(LegalWaiver model)
    {
        // Remove navigation property from validation
        ModelState.Remove(nameof(model.ParentProfile));

        if (ModelState.IsValid)
        {
            // Capture exact time and IP for the legal ledger
            model.SignedDate = DateTime.Now;
            model.IPAddress = HttpContext.Connection.RemoteIpAddress?.ToString();

            context.LegalWaivers.Add(model);
            await context.SaveChangesAsync();

            // Send them back to their dashboard once signed
            return RedirectToAction(nameof(Dashboard));
        }

        return View(model);
    }

    // GET: /Parent/MedicalRoster
    /// <summary>
    /// Retrieves the current parent's dancer roster for viewing and managing medical information.
    /// </summary>
    /// <return>
    /// A view containing the parent's linked dancers, or an unauthorized or not found result when the user or parent profile cannot be resolved.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> MedicalRoster()
    {
        ApplicationUser? user = await userManager.GetUserAsync(User);
        if (user == null) return Unauthorized();

        ParentProfile? profile = await context.ParentProfiles
            .Include(p => p.Dancers)
            .FirstOrDefaultAsync(p => p.UserId == user.Id);

        if (profile == null) return NotFound("Parent profile not found.");

        return View(profile.Dancers);
    }

    // GET: /Parent/UpdateMedical/{id}
    /// <summary>
    /// Retrieves the dancer record for the medical and allergy alert update form.
    /// </summary>
    /// <param name="id">The identifier of the dancer whose medical information is being updated.</param>
    /// <returns>The update view populated with the dancer record, or a not found result if no matching dancer exists.</returns>
    [HttpGet]
    public async Task<IActionResult> UpdateMedical(int id)
    {
        Dancer? dancer = await context.Dancers.FindAsync(id);
        if (dancer == null) return NotFound();

        return View(dancer);
    }

    // POST: /Parent/UpdateMedical/{id}
    /// <summary>
    /// Updates the medical information for an existing dancer and returns to the medical roster.
    /// </summary>
    /// <param name="id">The identifier of the dancer whose medical information is being updated.</param>
    /// <param name="model">The dancer data containing the updated medical notes, allergies, EpiPen requirement, and inhaler status.</param>
    /// <returns>A redirect to the medical roster when successful, or a not found result if the dancer cannot be matched.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateMedical(int id, Dancer model)
    {
        if (id != model.Id) return NotFound();

        Dancer? existingDancer = await context.Dancers.FindAsync(id);
        if (existingDancer == null) return NotFound();

        // We only map the medical fields here. This prevents a nasty bug 
        // where posting this form accidentally overwrites the dancer's 
        // costume sizes or skill levels with nulls!
        existingDancer.MedicalNotes = model.MedicalNotes;
        existingDancer.Allergies = model.Allergies;
        existingDancer.RequiresEpiPen = model.RequiresEpiPen;
        existingDancer.CarriesInhaler = model.CarriesInhaler;

        await context.SaveChangesAsync();

        return RedirectToAction(nameof(MedicalRoster));
    }

    // GET: /Parent/EditDancer/{id}
    /// <summary>
    /// Displays the edit form for a dancer associated with the current parent profile.
    /// </summary>
    /// <param name="id">The identifier of the dancer to edit.</param>
    /// <returns>The edit dancer view when found; otherwise, an unauthorized, not found, or redirect result.</returns>
    [HttpGet]
    public async Task<IActionResult> EditDancer(int id)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Unauthorized();
        }

        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Parent profile not found.");
        }

        Dancer? dancer = await context.Dancers
            .FirstOrDefaultAsync(
                d => d.Id == id && d.ParentProfileId == profile.Id);

        if (dancer == null)
        {
            TempData["ErrorMessage"] = "Dancer not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        return View(dancer);
    }

    // POST: /Parent/EditDancer/{id}
    /// <summary>
    /// Updates an existing dancer profile owned by the authenticated parent and saves the allowed profile, skill, and medical information changes.
    /// </summary>
    /// <param name="id">The identifier of the dancer profile to update.</param>
    /// <param name="model">The dancer data submitted from the edit form.</param>
    /// <returns>An action result that redirects to the dashboard on success, returns an error result when access or ownership checks fail, or redisplay the form when validation fails.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditDancer(int id, Dancer model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        string? userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Unauthorized();
        }

        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Parent profile not found.");
        }

        Dancer? existingDancer = await context.Dancers
            .FirstOrDefaultAsync(
                d => d.Id == id && d.ParentProfileId == profile.Id);

        if (existingDancer == null)
        {
            TempData["ErrorMessage"] = "Dancer not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        // Remove navigation properties before checking ModelState
        ModelState.Remove(nameof(model.Parent));
        ModelState.Remove(nameof(model.Enrollments));

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // Map only parent-editable fields so foreign keys stay intact
        existingDancer.FirstName = model.FirstName;
        existingDancer.LastName = model.LastName;
        existingDancer.DateOfBirth = model.DateOfBirth;
        existingDancer.SkillLevel = model.SkillLevel;
        existingDancer.MedicalAlerts = model.MedicalAlerts;
        existingDancer.MedicalNotes = model.MedicalNotes;
        existingDancer.Allergies = model.Allergies;
        existingDancer.RequiresEpiPen = model.RequiresEpiPen;
        existingDancer.CarriesInhaler = model.CarriesInhaler;

        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"{existingDancer.FirstName}'s profile has been updated.";

        return RedirectToAction(nameof(Dashboard));
    }
    //POST
    /// <summary>
    /// Removes the specified dancer from the current parent's family profile, including any associated enrollments.
    /// </summary>
    /// <param name="id">The identifier of the dancer to delete.</param>
    /// <returns>A redirect to the dashboard, or an authorization or not found result when the request cannot be completed.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDancer(int id)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Unauthorized();
        }

        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Parent profile not found.");
        }

        Dancer? dancer = await context.Dancers
            .Include(d => d.Enrollments)
            .FirstOrDefaultAsync(
                d => d.Id == id && d.ParentProfileId == profile.Id);

        if (dancer == null)
        {
            TempData["ErrorMessage"] = "Dancer not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        string dancerName = $"{dancer.FirstName} {dancer.LastName}";

        if (dancer.Enrollments.Any())
        {
            context.Enrollments.RemoveRange(dancer.Enrollments);
        }

        context.Dancers.Remove(dancer);
        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"{dancerName} has been removed from your family profile.";

        return RedirectToAction(nameof(Dashboard));
    }

    //POST: /Parent/UpdateCostumeStatus
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCostumeStatus(int orderId, string orderStatus)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null)
        {
            return Unauthorized();
        }

        ParentProfile? profile = await context.ParentProfiles
            .FirstOrDefaultAsync(p => p.UserId == userId);

        if (profile == null)
        {
            return NotFound("Parent profile not found.");
        }

        CostumeOrder? order = await context.CostumeOrders
            .Include(c => c.Dancer)
            .Include(c => c.DanceClass)
            .FirstOrDefaultAsync(c => c.Id == orderId && c.Dancer != null && c.Dancer.ParentProfileId == profile.Id);

        if (order == null)
        {
            TempData["ErrorMessage"] = "Costume order not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        order.OrderStatus = orderStatus;

        if (orderStatus == "Ordered" || orderStatus == "Received")
        {
            order.IsBindingConfirmed = true;
            order.ConfirmedAt ??= DateTime.Now;
        }
        else
        {
            order.IsBindingConfirmed = false;
        }

        await context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Updated {order.Dancer?.FirstName}'s " +
                                     $"{order.CostumeName} status to '{orderStatus}'.";

        return RedirectToAction(nameof(Dashboard));
    }


    private string? ConsumeFreshLoginCompCongrats(
        IEnumerable<Dancer> dancers)
    {
        if (HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.ISessionFeature>() == null)
        {
            return null;
        }

        string? loginFlag =
            HttpContext.Session.GetString("FreshCompLoginCheck");

        if (loginFlag != "1")
        {
            return null;
        }

        HttpContext.Session.Remove("FreshCompLoginCheck");

        Dancer? acceptedDancer = dancers.FirstOrDefault(
            d => d.CompetitionTeamAcceptedByDirector);

        if (acceptedDancer == null)
        {
            return null;
        }

        return $"Congratulations! {acceptedDancer.FullName} has " +
               "been accepted onto the competition team.";
    }
}