using System.ComponentModel.DataAnnotations;
using EatonvilleDanceStudio.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EatonvilleDanceStudio.ViewModels;

public class PrivateLessonsViewModel
{
    public List<PrivateLessonBlock> OpenBlocks { get; set; } = [];

    public bool IsParent { get; set; }

    public bool IsAuthenticated { get; set; }

    public bool IsApprovedParent { get; set; }

    public List<SelectListItem> DancerOptions { get; set; } = [];

    public List<SelectListItem> InstructorOptions { get; set; } = [];

    public PrivateLessonRequestInput Request { get; set; } = new();

    public string Honeypot { get; set; } = string.Empty;

    public string TurnstileToken { get; set; } = string.Empty;
}

public class PrivateLessonRequestInput
{
    [Required]
    [Range(1, int.MaxValue)]
    public int? DancerId { get; set; }

    [Required]
    public string InstructorId { get; set; } = string.Empty;

    [Required]
    [StringLength(500, MinimumLength = 10)]
    public string Reason { get; set; } = string.Empty;
}