using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;

namespace EatonvilleDanceStudio.ViewModels;

/// <summary>
/// Holds schedule, attendance, safety alerts, private lessons,
/// studio messages, and payroll data for the Instructor Dashboard.
/// </summary>
public class InstructorDashboardViewModel
{
    public required ApplicationUser Instructor { get; set; }

    public List<DanceClass> AssignedClasses { get; set; } =
        new List<DanceClass>();

    public List<DanceClass> TodaysSchedule { get; set; } =
        new List<DanceClass>();

    public List<DanceClass> UpcomingSchedule { get; set; } =
        new List<DanceClass>();

    // Class IDs that already have attendance logged for today
    public HashSet<int> AttendanceTakenClassIds { get; set; } =
        new HashSet<int>();

    // Top KPI summary values
    public int TotalEnrolledDancers { get; set; }

    public decimal PendingHours { get; set; }

    public decimal ApprovedHours { get; set; }

    public decimal TotalHours => PendingHours + ApprovedHours;

    // Safety watchlist for dancers in this instructor's classes
    public List<DancerMedicalAlertItem> MedicalAlerts { get; set; } =
        new List<DancerMedicalAlertItem>();

    // Recent studio blasts and direct messages for this instructor
    public List<StudioMessage> RecentMessages { get; set; } =
        new List<StudioMessage>();

    // Upcoming studio events assigned to this instructor
    public List<StudioEvent> UpcomingEvents { get; set; } =
        new List<StudioEvent>();



    // Pre-filled with today's date so the form never shows 01/01/0001
    public InstructorTimeLog NewLog { get; set; } =
        new InstructorTimeLog
        {
            Date = DateTime.Today,
            Hours = 1.0m
        };

    // History of the instructor's recently logged hours
    public List<InstructorTimeLog> RecentTimeLogs { get; set; } =
        new List<InstructorTimeLog>();

    // Pre-filled with sane defaults for opening a private lesson slot
    public PrivateLessonBlock NewLessonBlock { get; set; } =
        new PrivateLessonBlock
        {
            Date = DateTime.Today,
            StartTime = new TimeSpan(15, 0, 0),
            EndTime = new TimeSpan(16, 0, 0)
        };

    // Upcoming private lesson blocks, both booked and open
    public List<PrivateLessonBlock> PrivateLessons { get; set; } =
        new List<PrivateLessonBlock>();

    public List<RehearsalVideo> RehearsalVideos { get; set; } =
        new List<RehearsalVideo>();
}

/// <summary>
/// Summarizes a dancer's medical or allergy alert for quick
/// instructor visibility before class starts.
/// </summary>
public class DancerMedicalAlertItem
{
    public int DancerId { get; set; }

    public string DancerName { get; set; } = string.Empty;

    public string ClassNames { get; set; } = string.Empty;

    public bool RequiresEpiPen { get; set; }

    public bool CarriesInhaler { get; set; }

    public string? Allergies { get; set; }

    public string? MedicalAlerts { get; set; }

    public string? MedicalNotes { get; set; }
}