using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.ViewModels;
using EatonvilleDanceStudio.Data;

namespace EatonvilleDanceStudio.Controllers;

// Locked down to satisfy the security requirement of Issue #66
[Authorize(Roles = "Instructor")]
public class InstructorController(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager)
    : Controller
{
    // GET: /Instructor/Dashboard
    /// <summary>
    /// Displays the instructor's dashboard with schedule, enrollment
    /// counts, attendance status, dancer safety alerts, private
    /// lessons, studio messages, and payroll hours.
    /// </summary>
    public async Task<IActionResult> Dashboard()
    {
        // Identify current logged-in Instructor
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        ApplicationUser? instructor =
            await userManager.FindByIdAsync(userId);
        if (instructor == null) return NotFound();

        // Fetch assigned classes with enrolled dancers for counts/alerts
        List<DanceClass> assignedClasses = await context.DanceClasses
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Dancer)
            .Where(c => c.InstructorId == userId)
            .ToListAsync();

        DayOfWeek todayEnum = DateTime.Today.DayOfWeek;
        string today = todayEnum.ToString();

        List<int> assignedClassIds = assignedClasses
            .Select(c => c.Id)
            .ToList();

        // Check which assigned classes already have attendance today
        List<int> takenClassIds = await context.AttendanceRecords
            .Where(a => a.Date == DateTime.Today
                        && a.Enrollment != null
                        && assignedClassIds.Contains(
                            a.Enrollment.DanceClassId))
            .Select(a => a.Enrollment!.DanceClassId)
            .Distinct()
            .ToListAsync();

        // Build unique dancer count and medical safety watchlist
        Dictionary<int, (Dancer Dancer, List<string> Classes)> dancerMap =
            new Dictionary<int, (Dancer, List<string>)>();

        foreach (DanceClass danceClass in assignedClasses)
        {
            foreach (Enrollment enrollment in danceClass.Enrollments)
            {
                if (enrollment.Dancer == null) continue;

                int dancerId = enrollment.Dancer.Id;
                if (!dancerMap.TryGetValue(
                    dancerId,
                    out (Dancer Dancer, List<string> Classes) entry))
                {
                    entry = (enrollment.Dancer, new List<string>());
                    dancerMap[dancerId] = entry;
                }

                if (!entry.Classes.Contains(danceClass.ClassName))
                {
                    entry.Classes.Add(danceClass.ClassName);
                }
            }
        }

        List<DancerMedicalAlertItem> medicalAlerts =
            new List<DancerMedicalAlertItem>();

        foreach ((Dancer dancer, List<string> classList)
            in dancerMap.Values)
        {
            bool hasAlert = dancer.RequiresEpiPen
                || dancer.CarriesInhaler
                || !string.IsNullOrWhiteSpace(dancer.Allergies)
                || !string.IsNullOrWhiteSpace(dancer.MedicalAlerts)
                || !string.IsNullOrWhiteSpace(dancer.MedicalNotes);

            if (!hasAlert) continue;

            medicalAlerts.Add(new DancerMedicalAlertItem
            {
                DancerId = dancer.Id,
                DancerName = dancer.FullName,
                ClassNames = string.Join(", ", classList),
                RequiresEpiPen = dancer.RequiresEpiPen,
                CarriesInhaler = dancer.CarriesInhaler,
                Allergies = dancer.Allergies,
                MedicalAlerts = dancer.MedicalAlerts,
                MedicalNotes = dancer.MedicalNotes
            });
        }

        List<DancerMedicalAlertItem> orderedAlerts = medicalAlerts
            .OrderByDescending(a => a.RequiresEpiPen)
            .ThenByDescending(a => a.CarriesInhaler)
            .ThenBy(a => a.DancerName)
            .ToList();

        // Fetch upcoming private lesson slots today or later
        List<PrivateLessonBlock> privateLessons = await context
            .PrivateLessonBlocks
            .Where(p => p.InstructorId == userId
                        && p.Date >= DateTime.Today)
            .OrderBy(p => p.Date)
            .ThenBy(p => p.StartTime)
            .ToListAsync();

        // Fetch all logs to calculate accurate payroll KPI totals
        List<InstructorTimeLog> allLogs = await context
            .InstructorTimeLogs
            .Where(t => t.InstructorId == userId)
            .OrderByDescending(t => t.Date)
            .ToListAsync();

        // Fetch 5 most recent studio blasts or direct messages
        List<StudioMessage> recentMessages = await context.StudioMessages
            .Include(m => m.Sender)
            .Where(m => m.ReceiverId == userId || m.ReceiverId == null)
            .OrderByDescending(m => m.SentAt)
            .Take(5)
            .ToListAsync();

        // Fetch upcoming studio events assigned to this instructor
        List<StudioEvent> upcomingEvents = await context.StudioEvents
            .Where(e => e.InstructorId == userId
                        && e.StartTime >= DateTime.Now)
            .OrderBy(e => e.StartTime)
            .Take(5)
            .ToListAsync();

        // Fetch rehearsal videos for this instructor's assigned classes
        List<RehearsalVideo> rehearsalVideos = await context
            .RehearsalVideos
            .Include(v => v.DanceClass)
            .Where(v => assignedClassIds.Contains(v.DanceClassId))
            .OrderByDescending(v => v.UpLoadedAt)
            .ToListAsync();



        InstructorDashboardViewModel viewModel =
            new InstructorDashboardViewModel
            {
                Instructor = instructor,
                AssignedClasses = assignedClasses,
                TodaysSchedule = assignedClasses
                    .Where(c => string.Equals(
                        c.DayOfWeek,
                        today,
                        StringComparison.OrdinalIgnoreCase))
                    .OrderBy(c => c.StartTime)
                    .ToList(),
                UpcomingSchedule = assignedClasses
                    .Where(c => !string.Equals(
                        c.DayOfWeek,
                        today,
                        StringComparison.OrdinalIgnoreCase))
                    .OrderBy(c => GetDaysUntilDay(
                        c.DayOfWeek, todayEnum))
                    .ThenBy(c => c.StartTime)
                    .ToList(),
                AttendanceTakenClassIds = new HashSet<int>(takenClassIds),
                TotalEnrolledDancers = dancerMap.Count,
                PendingHours = allLogs
                    .Where(t => !t.IsApproved)
                    .Sum(t => t.Hours),
                ApprovedHours = allLogs
                    .Where(t => t.IsApproved)
                    .Sum(t => t.Hours),
                MedicalAlerts = orderedAlerts,
                RecentMessages = recentMessages,
                UpcomingEvents = upcomingEvents,
                RehearsalVideos = rehearsalVideos,
                PrivateLessons = privateLessons,
                RecentTimeLogs = allLogs.Take(10).ToList()
            };

        return View(viewModel);
    }

    /// <summary>
    /// Returns how many days ahead a weekday falls from today so
    /// upcoming classes sort chronologically instead of A-Z.
    /// </summary>
    private static int GetDaysUntilDay(
        string? dayName,
        DayOfWeek today)
    {
        if (!Enum.TryParse<DayOfWeek>(
            dayName,
            ignoreCase: true,
            out DayOfWeek targetDay))
        {
            return 8;
        }

        int offset = ((int)targetDay - (int)today + 7) % 7;
        return offset == 0 ? 7 : offset;
    }

    // POST: /Instructor/LogHours
    /// <summary>
    /// Logs instructor work hours and submits them for Director review.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LogHours(
        InstructorDashboardViewModel model)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        bool validHours = model.NewLog.Hours >= 0.25m
                          && model.NewLog.Hours <= 16.0m;

        if (validHours && model.NewLog.Date != default)
        {
            InstructorTimeLog timeLog = new InstructorTimeLog
            {
                InstructorId = userId,
                Date = model.NewLog.Date,
                Hours = model.NewLog.Hours,
                Description = string.IsNullOrWhiteSpace(
                    model.NewLog.Description)
                    ? null
                    : model.NewLog.Description.Trim(),
                IsApproved = false
            };

            context.InstructorTimeLogs.Add(timeLog);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Hours logged and sent to Director for approval.";
        }
        else
        {
            TempData["ErrorMessage"] =
                "Enter a valid date and hours between 0.25 and 16.";
        }

        return RedirectToAction(nameof(Dashboard));
    }

    // POST: /Instructor/AddPrivateLesson
    /// <summary>
    /// Creates a new private lesson block for the instructor and stores it in the database
    /// if the provided date and time range are valid.
    /// </summary>
    /// <param name="model">The view model containing the details of the new private lesson block.</param>
    /// <returns>A redirect to the dashboard view. If the operation is unsuccessful,
    /// an error message is added to TempData.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPrivateLesson(
        InstructorDashboardViewModel model)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        bool isValidDate = model.NewLessonBlock.Date >= DateTime.Today;
        bool isValidTime = model.NewLessonBlock.StartTime
                           < model.NewLessonBlock.EndTime;

        if (isValidDate && isValidTime)
        {
            PrivateLessonBlock block = new PrivateLessonBlock
            {
                InstructorId = userId,
                Date = model.NewLessonBlock.Date,
                StartTime = model.NewLessonBlock.StartTime,
                EndTime = model.NewLessonBlock.EndTime,
                IsBooked = false
            };

            context.PrivateLessonBlocks.Add(block);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Private lesson block opened!";
        }
        else
        {
            TempData["ErrorMessage"] =
                "Invalid date/time range. Start time must be before end time.";
        }

        return RedirectToAction(nameof(Dashboard));
    }

    // GET: /Instructor/Roster/{id}
    /// <summary>
    /// Retrieves the roster for a specified dance class and date, displaying attendance records
    /// for all enrolled students.
    /// </summary>
    /// <param name="id">The identifier of the dance class.</param>
    /// <param name="date">The date for which the roster is being retrieved. If null, today's date is used.</param>
    /// <returns>An <see cref="IActionResult"/> that renders the class roster view or an error result if the class is not found or the user is unauthorized.</returns>
    public async Task<IActionResult> Roster(int id, DateTime? date)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        DateTime selectedDate = date ?? DateTime.Today;

        DanceClass? danceClass = await context.DanceClasses
            .Include(c => c.Enrollments)
                .ThenInclude(e => e.Dancer)
            .FirstOrDefaultAsync(c => c.Id == id && c.InstructorId == userId);

        if (danceClass == null) return NotFound();

        Dictionary<int, AttendanceRecord> existingRecords = await context
            .AttendanceRecords
            .Where(a => a.Enrollment!.DanceClassId == id
                        && a.Date == selectedDate)
            .ToDictionaryAsync(a => a.EnrollmentId);

        List<AttendanceRecord> attendanceList = new List<AttendanceRecord>();

        foreach (Enrollment enrollment in danceClass.Enrollments)
        {
            if (existingRecords.TryGetValue(
                enrollment.Id, out AttendanceRecord? existingRecord))
            {
                existingRecord.Enrollment = enrollment;
                attendanceList.Add(existingRecord);
            }
            else
            {
                attendanceList.Add(new AttendanceRecord
                {
                    EnrollmentId = enrollment.Id,
                    Enrollment = enrollment,
                    Date = selectedDate,
                    Status = "Present"
                });
            }
        }

        ClassRosterViewModel viewModel = new ClassRosterViewModel
        {
            DanceClass = danceClass,
            ClassDate = selectedDate,
            AttendanceList = attendanceList
        };

        return View(viewModel);
    }

    // POST: /Instructor/SubmitAttendance
    /// <summary>
    /// Processes and saves attendance records for a specific dance class and date.
    /// </summary>
    /// <param name="model">The view model containing the class details, date, and attendance records to be submitted.</param>
    /// <returns>An IActionResult that redirects to the Roster view with updated attendance data, or an Unauthorized result if the user ID is not found.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitAttendance(ClassRosterViewModel model)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        foreach (AttendanceRecord record in model.AttendanceList)
        {
            if (record.Id > 0)
            {
                context.AttendanceRecords.Update(record);
            }
            else
            {
                context.AttendanceRecords.Add(record);
            }
        }

        await context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Attendance successfully saved!";

        return RedirectToAction(nameof(Roster),
            new
            {
                id = model.DanceClass.Id,
                date = model.ClassDate.ToString("yyyy-MM-dd")
            });
    }

    // GET: /Instructor/Board/{id}
    /// <summary>
    /// Displays the board view for a specific dance class, including announcements and pagination.
    /// </summary>
    /// <param name="id">The identifier of the dance class.</param>
    /// <param name="page">The current page number for the paginated list of announcements. Defaults to 1.</param>
    /// <returns>A view displaying the dance class board, including its announcements and pagination details.</returns>
    public async Task<IActionResult> Board(int id, int page = 1)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        DanceClass? danceClass = await context.DanceClasses
            .FirstOrDefaultAsync(c => c.Id == id && c.InstructorId == userId);

        if (danceClass == null) return NotFound();

        int pageSize = 5;
        int totalPosts = await context.ClassAnnouncements
            .CountAsync(a => a.DanceClassId == id);

        int totalPages = (int)Math.Ceiling(totalPosts / (double)pageSize);
        if (totalPages == 0) totalPages = 1;

        List<ClassAnnouncement> announcements = await context
            .ClassAnnouncements
            .Where(a => a.DanceClassId == id)
            .OrderByDescending(a => a.DatePosted)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ClassBoardViewModel viewModel = new ClassBoardViewModel
        {
            DanceClass = danceClass,
            Announcements = announcements,
            CurrentPage = page,
            TotalPages = totalPages
        };

        return View(viewModel);
    }

    // POST: /Instructor/PostAnnouncement
    /// <summary>
    /// Handles the posting of a new announcement for a specific dance class.
    /// Validates that the instructor has permission to post for the specified class,
    /// creates a new announcement, and saves it to the database.
    /// </summary>
    /// <param name="model">The view model containing the details of the new announcement,
    /// including the message, title, and related class information.</param>
    /// <returns>A redirection to the class board view upon successful posting of the announcement,
    /// or an unauthorized response if the instructor is not permitted to post for the class.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostAnnouncement(ClassBoardViewModel model)
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        DanceClass? danceClass = await context.DanceClasses
            .FirstOrDefaultAsync(c => c.Id == model.NewAnnouncement.DanceClassId
                                      && c.InstructorId == userId);

        if (danceClass != null)
        {
            ClassAnnouncement safeAnnouncement = new ClassAnnouncement
            {
                DanceClassId = danceClass.Id,
                Title = model.NewAnnouncement.Title,
                Message = model.NewAnnouncement.Message,
                DatePosted = DateTime.Now
            };

            context.ClassAnnouncements.Add(safeAnnouncement);
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Announcement successfully posted!";
        }
        else
        {
            TempData["ErrorMessage"] =
                "You do not have permission to post for this class";
        }

        return RedirectToAction(nameof(Board),
            new { id = model.NewAnnouncement.DanceClassId });
    }

    // GET: /Instructor/Inbox
    /// <summary>
    /// Retrieves a list of messages from the studio inbox for the currently logged-in instructor.
    /// Messages include those sent by or received by the user, as well as messages with no specific receiver (e.g., announcements).
    /// </summary>
    /// <returns>Returns a view containing the list of studio messages ordered by the time they were sent.</returns>
    public async Task<IActionResult> Inbox()
    {
        string? userId = userManager.GetUserId(User);
        if (userId == null) return Unauthorized();

        List<StudioMessage> messages = await context.StudioMessages
            .Include(m => m.Sender)
            // Fix: Check for m.ReceiverId == null instead of MessageType
            .Where(m => m.ReceiverId == userId || m.SenderId == userId || m.ReceiverId == null)
            .OrderByDescending(m => m.SentAt)
            .ToListAsync();

        return View(messages);
    }
}