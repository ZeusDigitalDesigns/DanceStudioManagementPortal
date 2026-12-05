using System.Linq;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EatonvilleDanceStudio.Controllers
{
    /// <summary>
    /// Handles public studio rental inquiry requests, including
    /// displaying the inquiry form and processing submitted availability requests.
    /// </summary>
    [AllowAnonymous]
    public class StudioRentalsController : Controller
    {
        private readonly ApplicationDbContext databaseContext;
        private readonly UserManager<ApplicationUser> userManager;

        public StudioRentalsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> manager)
        {
            databaseContext = context;
            userManager = manager;
        }

        // GET: /StudioRentals
        [HttpGet]
        public IActionResult Index()
        {
            StudioRentalInquiryViewModel model =
                new StudioRentalInquiryViewModel();

            return View(model);
        }

        // POST: /StudioRentals
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(
            StudioRentalInquiryViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            IList<ApplicationUser> directors =
                await userManager.GetUsersInRoleAsync("Director");
            ApplicationUser? director = directors.FirstOrDefault();

            if (director == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Unable to route your request right now. Please try again later.");
                return View(model);
            }

            StudioMessage message = new StudioMessage
            {
                SenderId = director.Id,
                ReceiverId = director.Id,
                Subject =
                    $"Studio rental availability request from {model.RenterName}",
                Body =
                    "Please provide the most up-to-date reservation " +
                    "availability for open days over the next three months.\n\n" +
                    $"Visitor Name: {model.RenterName}\n" +
                    $"Email: {model.RenterEmail}\n" +
                    "Preferred Date(s) or Time Window: " +
                    $"{model.RequestedDatesAndTimes ?? "None specified"}\n" +
                    "Event or Rehearsal Details: " +
                    $"{model.EventDetails ?? "None provided"}",
                SentAt = System.DateTime.Now,
                IsRead = false
            };

            databaseContext.StudioMessages.Add(message);
            await databaseContext.SaveChangesAsync();

            TempData["RentalSuccess"] =
                "Your request for the most up-to-date open-day availability " +
                "for the next three months has been sent to the studio.";

            return RedirectToAction(nameof(Index));
        }
    }
}