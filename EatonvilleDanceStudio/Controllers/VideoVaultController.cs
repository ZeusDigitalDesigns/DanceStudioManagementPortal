using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EatonvilleDanceStudio.Controllers;

/// <summary>
/// Manages the Choreography and Rehearsal Video Vault, scoping
/// practice videos to specific classes for at-home rehearsal.
/// </summary>
[Authorize(Roles = "Director,Instructor,Parent,Dancer")]
public class VideoVaultController(
    ApplicationDbContext context,
    IWebHostEnvironment env)
    : Controller
{
    // Max upload size (500 MB) matching request limits.
    private const long MaxVideoBytes = 524_288_000;

    // Allowed browser-friendly video file extensions.
    private static readonly HashSet<string> AllowedExt =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4",
            ".webm",
            ".mov"
        };

    // Maps safe extensions to HTTP MIME content types.
    private static readonly Dictionary<string, string> MimeTypes =
        new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase)
        {
            { ".mp4", "video/mp4" },
            { ".webm", "video/webm" },
            { ".mov", "video/quicktime" }
        };

    // GET: /VideoVault?danceClassId=5
    // Lists rehearsal videos filtered by class and flags any
    // local files that are missing on disk.
    [HttpGet]
    public async Task<IActionResult> Index(int? danceClassId)
    {
        List<DanceClass> classes = await context.DanceClasses
            .OrderBy(c => c.ClassName)
            .ToListAsync();

        IQueryable<RehearsalVideo> query = context.RehearsalVideos
            .Include(v => v.DanceClass)
            .OrderByDescending(v => v.UpLoadedAt);

        if (danceClassId.HasValue)
        {
            query = query.Where(
                v => v.DanceClassId == danceClassId.Value);
        }

        ViewBag.ClassFilter = new SelectList(
            classes,
            "Id",
            "ClassName",
            danceClassId);

        List<RehearsalVideo> videos = await query.ToListAsync();

        // Track local videos whose physical file is missing.
        HashSet<int> missingVideoIds = new HashSet<int>();
        string privateFolder = Path.Combine(
            env.ContentRootPath,
            "App_Data",
            "PrivateVideos");

        foreach (RehearsalVideo item in videos)
        {
            if (!item.IsLocalFile)
            {
                continue;
            }

            string fileName = Path.GetFileName(item.VideoUrl);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                missingVideoIds.Add(item.RehearsalVideoId);
                continue;
            }

            string filePath = Path.Combine(
                privateFolder, fileName);

            if (!System.IO.File.Exists(filePath))
            {
                missingVideoIds.Add(item.RehearsalVideoId);
            }
        }

        ViewBag.MissingVideoIds = missingVideoIds;
        return View(videos);
    }

    // GET: /VideoVault/Create
    // Renders the upload form for Directors and Instructors.
    [HttpGet]
    [Authorize(Roles = "Director,Instructor")]
    public async Task<IActionResult> Create()
    {
        await PopulateClassesDropdownAsync(null);
        RehearsalVideoUploadViewModel model =
            new RehearsalVideoUploadViewModel();
        return View(model);
    }

    /// <summary>
    /// Validates uploads/links and stores local videos outside
    /// wwwroot so unauthenticated users cannot access media.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Director,Instructor")]
    [RequestSizeLimit(MaxVideoBytes)]
    [RequestFormLimits(
        MultipartBodyLengthLimit = MaxVideoBytes)]
    public async Task<IActionResult> Create(
        RehearsalVideoUploadViewModel model)
    {
        bool hasFile = model.VideoFile != null
            && model.VideoFile.Length > 0;
        bool hasUrl = !string.IsNullOrWhiteSpace(
            model.ExternalOrLocalUrl);

        if (!hasFile && !hasUrl)
        {
            ModelState.AddModelError(
                string.Empty,
                "Upload a video file or provide a link.");
        }

        if (hasFile && model.VideoFile != null)
        {
            string ext = Path.GetExtension(
                model.VideoFile.FileName);

            if (!AllowedExt.Contains(ext))
            {
                ModelState.AddModelError(
                    nameof(model.VideoFile),
                    "Only .mp4, .webm, and .mov are allowed.");
            }

            if (model.VideoFile.Length > MaxVideoBytes)
            {
                ModelState.AddModelError(
                    nameof(model.VideoFile),
                    "Video exceeds the 500 MB size limit.");
            }
        }
        else if (hasUrl && model.ExternalOrLocalUrl != null)
        {
            string rawUrl = model.ExternalOrLocalUrl.Trim();
            bool validUrl = Uri.TryCreate(
                    rawUrl, UriKind.Absolute, out Uri? parsed)
                && (parsed.Scheme == Uri.UriSchemeHttp
                    || parsed.Scheme == Uri.UriSchemeHttps);

            if (!validUrl)
            {
                ModelState.AddModelError(
                    nameof(model.ExternalOrLocalUrl),
                    "Enter a valid http:// or https:// URL.");
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateClassesDropdownAsync(
                model.DanceClassId);
            return View(model);
        }

        string savedPath = string.Empty;
        bool isLocal = false;

        if (hasFile && model.VideoFile != null)
        {
            string privateFolder = Path.Combine(
                env.ContentRootPath,
                "App_Data",
                "PrivateVideos");
            Directory.CreateDirectory(privateFolder);

            string ext = Path.GetExtension(
                model.VideoFile.FileName).ToLowerInvariant();
            string safeName = Guid.NewGuid().ToString() + ext;
            string fullPath = Path.Combine(
                privateFolder, safeName);

            using (FileStream stream = new FileStream(
                fullPath, FileMode.Create))
            {
                await model.VideoFile.CopyToAsync(stream);
            }

            // Store filename only; Stream resolves the path.
            savedPath = safeName;
            isLocal = true;
        }
        else if (hasUrl && model.ExternalOrLocalUrl != null)
        {
            savedPath = model.ExternalOrLocalUrl.Trim();
            isLocal = false;
        }

        RehearsalVideo newVideo = new RehearsalVideo
        {
            Title = model.Title,
            Description = model.Description,
            DanceClassId = model.DanceClassId,
            VideoUrl = savedPath,
            IsLocalFile = isLocal,
            UpLoadedAt = DateTime.UtcNow
        };

        context.RehearsalVideos.Add(newVideo);
        await context.SaveChangesAsync();

        return RedirectToAction(
            nameof(Index),
            new { danceClassId = model.DanceClassId });
    }

    // Helper to populate the class selection dropdown.
    private async Task PopulateClassesDropdownAsync(
        int? selectedClassId)
    {
        List<DanceClass> classes = await context.DanceClasses
            .OrderBy(c => c.ClassName)
            .ToListAsync();

        ViewBag.DanceClasses = new SelectList(
            classes,
            "Id",
            "ClassName",
            selectedClassId);
    }

    /// <summary>
    /// Streams a local rehearsal video to authorized members
    /// with HTTP Range support for desktop and mobile seeking.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Stream(int id)
    {
        RehearsalVideo? video = await context.RehearsalVideos
            .AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.RehearsalVideoId == id);

        if (video == null || !video.IsLocalFile)
        {
            return NotFound();
        }

        // Strip any path segments to prevent path traversal.
        string fileName = Path.GetFileName(video.VideoUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return NotFound();
        }

        string fullPath = Path.Combine(
            env.ContentRootPath,
            "App_Data",
            "PrivateVideos",
            fileName);

        if (!System.IO.File.Exists(fullPath))
        {
            return NotFound();
        }

        string ext = Path.GetExtension(fileName);
        string contentType = MimeTypes.TryGetValue(
            ext, out string? mapped)
            ? mapped
            : "application/octet-stream";

        return PhysicalFile(
            fullPath,
            contentType,
            enableRangeProcessing: true);
    }

    // POST: /VideoVault/Delete/5
    /// <summary>
    /// Deletes a rehearsal video record and removes its local file
    /// from disk when applicable.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Director,Instructor")]
    public async Task<IActionResult> Delete(
        int id,
        bool returnToInstructor = false)
    {
        RehearsalVideo? video = await context.RehearsalVideos
            .Include(v => v.DanceClass)
            .FirstOrDefaultAsync(v => v.RehearsalVideoId == id);

        if (video == null)
        {
            TempData["ErrorMessage"] = "Practice video not found.";
            return RedirectAfterDelete(returnToInstructor);
        }

        // Directors can delete any video; instructors only their classes
        string? currentUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);
        bool isDirector = User.IsInRole("Director");
        bool ownsClass = video.DanceClass != null
            && video.DanceClass.InstructorId == currentUserId;

        if (!isDirector && !ownsClass)
        {
            return Forbid();
        }

        // Remove local video file from App_Data/PrivateVideos if present
        if (video.IsLocalFile)
        {
            string fileName = Path.GetFileName(video.VideoUrl);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                string fullPath = Path.Combine(
                    env.ContentRootPath,
                    "App_Data",
                    "PrivateVideos",
                    fileName);

                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
        }

        string deletedTitle = video.Title;
        context.RehearsalVideos.Remove(video);
        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"Deleted practice video \"{deletedTitle}\".";

        return RedirectAfterDelete(returnToInstructor);
    }

    // Routes back to Instructor Dashboard or Video Vault after delete.
    private IActionResult RedirectAfterDelete(bool returnToInstructor)
    {
        if (returnToInstructor)
        {
            return RedirectToAction("Dashboard", "Instructor");
        }

        return RedirectToAction(nameof(Index));
    }
}