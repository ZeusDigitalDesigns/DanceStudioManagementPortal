using EatonvilleDanceStudio.Models;

namespace EatonvilleDanceStudio.ViewModels;

/// <summary>
/// Represents the view model for displaying public details of a single dance class
/// along with enrollment context for signed-in approved parents.
/// </summary>
public class ClassDetailsViewModel
{
    public required DanceClass DanceClass { get; set; }
    public List<Dancer> MyDancers { get; set; } = new();
    public bool IsApprovedParent { get; set; }
}
