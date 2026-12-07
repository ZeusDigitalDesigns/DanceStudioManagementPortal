using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EatonvilleDanceStudio.ViewModels;

/// <summary>
/// View model for managing instructors.
/// </summary>
public class ManageInstructorsViewModel
{
    public List<InstructorSummaryItem> Instructors { get; set; } = new List<InstructorSummaryItem>();
    
    public List<ClassAssignmentItem> AllClasses { get; set; } = new List<ClassAssignmentItem>();
    
    public List<SelectListItem> InstructorOptions { get; set; } = new List<SelectListItem>();
    
    public decimal TotalPendingHours { get; set; }
    
    public decimal TotalApprovedHours { get; set; }
    
    public int UnassignedClassCount { get; set; }
    
    public InstructorInputModel NewInstructor { get; set; } = new InstructorInputModel();
    
    public LogInstructorHoursInputModel NewTimeLog { get; set; } = new LogInstructorHoursInputModel();
}

/// <summary>
/// Represents an Instructor in the system.
/// </summary>
public class InstructorSummaryItem
{
    public string InstructorId { get; set; } = string.Empty;
    
    public string FullName { get; set; } = string.Empty;
    
    public string Email { get; set; } = string.Empty;
    
    public string? PhoneNumber { get; set; }
    
    public decimal PendingHours { get; set; }
    
    public decimal ApprovedHours { get; set; }
    
    public decimal TotalHours => PendingHours + ApprovedHours;
    
    public int TimeLogCount { get; set; }
    
    public List<ClassAssignmentItem> AssignedClasses { get; set; } = new List<ClassAssignmentItem>();
}

/// <summary>
/// Class Assignment added to Instructor Summary
/// </summary>
public class ClassAssignmentItem
{
    public int ClassId { get; set; }
    
    public string ClassName { get; set; } = string.Empty;
    
    public string? InstructorId { get; set; }
    
    public string InstructorName { get; set; } = "Unassigned";
    
    public string ScheduleText { get; set; } = string.Empty;

}

/// <summary>
/// Validates input when a Director creates or edits an Instructor.
/// </summary>
public class InstructorInputModel
{
    [Required(ErrorMessage = "First name is required")]
    [StringLength(50)]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;
    
    [Required(ErrorMessage = "Last name is required")]
    [StringLength(50)]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;
    
    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [Display(Name = "Email Address")]
    public string Email { get; set; } = string.Empty;
    
    [Phone(ErrorMessage = "Enter a valid phone number.")]
    [Display(Name = "Phone Number")]
    public string? PhoneNumber { get; set; }
    
    [Required(ErrorMessage = "Temporary Password is Required.")]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    [Display(Name = "Temporary Password")]
    public string TemporaryPassword { get; set; } = string.Empty;
    
}

/// <summary>
/// Validates input when a Director logs payroll hours for an Instructor.
/// </summary>
public class LogInstructorHoursInputModel
{
    [Required(ErrorMessage = "Please select an Instructor.")]
    [Display(Name = "Instructor")]
    public string InstructorId { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Date)]
    [Display(Name = "Date worked")]
    public DateTime Date { get; set; } = DateTime.Today;
    
    [Required]
    [Range(0.25, 16.0, ErrorMessage = "Hours must be between 0.25 and 16.0.")]
    [Display(Name = "Hours Worked")]
    public decimal Hours { get; set; }
    
    [StringLength(200)]
    [Display(Name = "Notes / Description")]
    public string? Description { get; set; }
    
    [Display(Name = "Mark as Approved")]
    public bool IsApproved { get; set; }
        
}