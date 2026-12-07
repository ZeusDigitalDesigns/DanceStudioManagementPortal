using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.ViewModels;
using EatonvilleDanceStudio.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EatonvilleDanceStudio.Controllers;

[Authorize(Roles = "Director")]
public class DirectorController(
    ApplicationDbContext context,
    UserManager<ApplicationUser> userManager,
    ITuitionCalculatorService tuitionService,
    IWebHostEnvironment webHostEnvironment,
    INotificationService notificationService)
    : Controller
{
    // Inject UserManager so we can pull the list of parents for the dropdown

    // GET: /Director/PendingAccounts
    /// <summary>
    /// Retrieves a list of all parent profiles with a pending account status.
    /// </summary>
    /// <return>
    /// An IActionResult containing a view with a collection of parent profiles
    /// where the account status is "Pending".
    /// </return>
    public async Task<IActionResult> PendingAccounts()
    {
        // Fetch all profiles where the status is still pending
        List<ParentProfile> pending = await context.ParentProfiles
            .Where(p => p.AccountStatus == "Pending")
            .ToListAsync();

        return View(pending);
    }

    // POST: /Director/Approve
    /// <summary>
    /// Approves a parent profile by updating its account status to "Approved".
    /// </summary>
    /// <param name="id">
    /// The unique identifier of the parent profile to be approved.
    /// </param>
    /// <returns>
    /// An IActionResult that redirects to the PendingAccounts view.
    /// </returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        // Explicitly type the profile instead of using var
        ParentProfile? profile = await context.ParentProfiles.FindAsync(id);

        if (profile != null)
        {
            profile.AccountStatus = "Approved";
            await context.SaveChangesAsync();
        }

        return RedirectToAction(nameof(PendingAccounts));
    }

    // GET: /Director/CreateInvoice
    /// <summary>
    /// Displays a form for creating a new invoice, allowing the director to select a user to bill
    /// and specify invoice details such as description, amount, and due date.
    /// </summary>
    /// <returns>
    /// An IActionResult containing the view for creating a new invoice, pre-populated with a list of users
    /// to select as the recipient of the invoice.
    /// </returns>
    [HttpGet]
    public async Task<IActionResult> CreateInvoice()
    {
        CreateInvoiceViewModel viewModel = new CreateInvoiceViewModel();

        // Fetch all users to populate the "Bill To" dropdown
        List<ApplicationUser> users =
            await userManager.Users.ToListAsync();

        viewModel.UsersList = users.Select(u => new SelectListItem
        {
            Value = u.Id,
            Text = $"{u.FirstName} {u.LastName} ({u.Email})"
        }).ToList();

        return View(viewModel);
    }

    // POST: /Director/CreateInvoice
    /// <summary>
    /// Creates a new invoice for a specified user based on the provided details.
    /// </summary>
    /// <param name="model">
    /// An instance of CreateInvoiceViewModel containing the user ID, invoice description,
    /// amount, and other related invoice details.
    /// </param>
    /// <returns>
    /// An IActionResult that redirects to the ManageUsers view upon successful creation of the invoice
    /// or reloads the current view with validation messages if the model state is invalid.
    /// </returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateInvoice(CreateInvoiceViewModel model)
    {
        if (model.Amount != decimal.Round(
            model.Amount,
            2,
            MidpointRounding.AwayFromZero))
        {
            ModelState.AddModelError(
                nameof(model.Amount),
                "Invoice amounts cannot include fractions of a cent.");
        }

        if (ModelState.IsValid
            && await userManager.FindByIdAsync(model.UserId) == null)
        {
            ModelState.AddModelError(
                nameof(model.UserId),
                "The selected user could not be found.");
        }

        if (ModelState.IsValid)
        {
            Invoice newInvoice = new Invoice
            {
                UserId = model.UserId,
                Description = model.Description,
                Amount = model.Amount,
                DueDate = model.DueDate,
                CreatedDate = DateTime.UtcNow,
                Status = "Pending"
            };

            context.Invoices.Add(newInvoice);
            await context.SaveChangesAsync();

            // Send the boss back to the dashboard
            return RedirectToAction("ManageUsers");
        }

        // If form fails validation, reload the dropdown to prevent crashes
        List<ApplicationUser> users =
            await userManager.Users.ToListAsync();

        model.UsersList = users.Select(u => new SelectListItem
        {
            Value = u.Id,
            Text = $"{u.FirstName} {u.LastName} ({u.Email})"
        }).ToList();

        return View(model);
    }

    //GET
    /// <summary>
    /// Manages user interactions by displaying a dashboard for the Director.
    /// The dashboard includes active invoices, recent paid invoices, total outstanding balance,
    /// total past due amounts, and revenue generated for the current month.
    /// </summary>
    /// <returns>
    /// An IActionResult containing a view populated with the DirectorDashboardViewModel,
    /// which provides details about invoices and related financial data.
    /// </returns>
    [HttpGet]
    public async Task<IActionResult> ManageUsers(string costumeFilter = "all")
    {
        DirectorDashboardViewModel viewModel = new DirectorDashboardViewModel();

        // Fetch all Pending or Overdue invoices.
        // .Include(i => i.User) = access to the parent's name
        viewModel.ActiveInvoices = await context.Invoices
            .Include(i => i.User)
            .Where(i => i.Status != "Paid")
            .OrderBy(i => i.DueDate)
            .ToListAsync();

        // Fetch the last 10 Paid invoices for quick reference.
        viewModel.RecentPaidInvoices = await context.Invoices
            .Include(i => i.User)
            .Where(i => i.Status == "Paid")
            .OrderByDescending(i => i.CreatedDate)
            .Take(10)
            .ToListAsync();

        // Calculate total outstanding (everything unpaid)
        viewModel.TotalOutstanding = await context.Invoices
            .Where(i => i.Status != "Paid")
            .SumAsync(i => i.Amount);

        // Calculate Total PastDue (unpaid and late)
        viewModel.TotalPastDue = await context.Invoices
            .Where(i => i.Status != "Paid" && i.DueDate < DateTime.Now)
            .SumAsync(i => i.Amount);

        // Calculate Revenue This Month (Paid within the current month)
        DateTime startOfMonth = new DateTime(
            DateTime.Now.Year, DateTime.Now.Month, 1);

        viewModel.RevenueThisMonth = await context.Invoices
            .Where(i => i.Status == "Paid" && i.CreatedDate >= startOfMonth)
            .SumAsync(i => i.Amount);

        // Calculate Upcoming Events (upcoming events within the next 5 days)
        viewModel.UpcomingEvents = await context.StudioEvents
            .Include(e => e.Instructor)
            .Where(e => e.StartTime > DateTime.Now)
            .OrderBy(e => e.StartTime)
            .Take(5)
            .ToListAsync();

        List<CostumeOrder> allOrders = await context.CostumeOrders
            .Include(c => c.Dancer)
                .ThenInclude(d => d!.Parent)
            .Include(c => c.DanceClass)
            .OrderBy(c => c.ExpectedDeliveryDate)
            .ToListAsync();

        viewModel.TotalCostumeOrders = allOrders.Count;

        viewModel.PaidOrOrderedCostumeCount = allOrders.Count(
            c => c.PaymentStatus == "Paid"
                 || c.OrderStatus != "Not Ordered"
                 || c.IsBindingConfirmed);

        viewModel.PendingCostumeCount =
            viewModel.TotalCostumeOrders
            - viewModel.PaidOrOrderedCostumeCount;

        string normalized = (costumeFilter ?? "all").ToLowerInvariant();
        viewModel.CostumeFilter = normalized;

        if (normalized == "paid")
        {
            viewModel.CostumeOrders = allOrders
                .Where(c => c.PaymentStatus == "Paid"
                            || c.OrderStatus != "Not Ordered"
                            || c.IsBindingConfirmed)
                .ToList();
        }
        else if (normalized == "unpaid")
        {
            viewModel.CostumeOrders = allOrders
                .Where(c => c.PaymentStatus != "Paid"
                            && c.OrderStatus == "Not Ordered"
                            && !c.IsBindingConfirmed)
                .ToList();
        }
        else
        {
            viewModel.CostumeOrders = allOrders;
        }

        return View(viewModel);
    }

    // POST: /Director/ToggleCostumePaymentStatus
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCostumePaymentStatus(
        int id, string costumeFilter = "all")
    {
        CostumeOrder? order = await context.CostumeOrders.FindAsync(id);

        if (order == null)
        {
            return NotFound();
        }

        if (string.Equals(
                order.PaymentStatus,
                "Paid",
                StringComparison.OrdinalIgnoreCase))
        {
            order.PaymentStatus = "Unpaid";
        }
        else if (string.Equals(
                     order.PaymentStatus,
                     "Unpaid",
                     StringComparison.OrdinalIgnoreCase))
        {
            order.PaymentStatus = "Paid";
        }
        else
        {
            TempData["ErrorMessage"] =
                "This costume order has an unsupported payment status.";
            return RedirectToAction(
                nameof(ManageUsers), new { costumeFilter });
        }

        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"{order.CostumeName} payment status updated to " +
            $"{order.PaymentStatus}.";

        return RedirectToAction(nameof(ManageUsers), new { costumeFilter });
    }

    // POST: /Director/MarkInvoicePaid
    /// <summary>
    /// Marks the specified invoice as paid, saves the updated status, and sends a payment confirmation notification.
    /// </summary>
    /// <param name="invoiceId">
    /// The unique identifier of the invoice to mark as paid.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the user management view after processing the invoice payment status.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkInvoicePaid(int invoiceId)
    {
        Invoice? invoice = await context.Invoices
            .Include(i => i.User)
            .FirstOrDefaultAsync(i => i.Id == invoiceId);

        if (invoice != null)
        {
            if (string.Equals(
                invoice.Status,
                "Paid",
                StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] =
                    "This invoice has already been marked paid.";
                return RedirectToAction(nameof(ManageUsers));
            }

            if (!string.Equals(
                    invoice.Status,
                    "Pending",
                    StringComparison.OrdinalIgnoreCase)
                && !string.Equals(
                    invoice.Status,
                    "Overdue",
                    StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] =
                    "This invoice cannot be marked paid from its current status.";
                return RedirectToAction(nameof(ManageUsers));
            }

            if (invoice.Amount <= 0m
                || invoice.Amount != decimal.Round(
                    invoice.Amount,
                    2,
                    MidpointRounding.AwayFromZero))
            {
                TempData["ErrorMessage"] =
                    "This invoice has an invalid amount and cannot be marked paid.";
                return RedirectToAction(nameof(ManageUsers));
            }

            invoice.Status = "Paid";
            await context.SaveChangesAsync();

            ParentProfile? parent = await context.ParentProfiles
                .FirstOrDefaultAsync(p => p.UserId == invoice.UserId);

            string email = invoice.User?.Email ?? "";
            string phone = parent?.PrimaryPhone ?? "";
            string firstName =
                parent?.FirstName ?? invoice.User?.FirstName ?? "Parent";

            try
            {
                await notificationService.SendPaymentConfirmationAsync(
                    email,
                    phone,
                    firstName,
                    invoice.Amount);

                TempData["SuccessMessage"] =
                    "Invoice marked paid and receipt sent.";
            }
            catch (Exception)
            {
                TempData["SuccessMessage"] =
                    "Invoice marked paid, but the receipt could not be sent.";
            }
        }
        else
        {
            TempData["ErrorMessage"] = "Invoice could not be found.";
        }

        return RedirectToAction(nameof(ManageUsers));
    }

    //GET
    /// <summary>
    /// Prepares and displays a form for creating a new studio event.
    /// The form is pre-populated with dropdown options for instructors, event types, and room selections.
    /// </summary>
    /// <return>
    /// An IActionResult containing a view populated with a CreateStudioEventViewModel.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> CreateEvent()
    {
        CreateStudioEventViewModel viewModel = new CreateStudioEventViewModel();

        // Fetch only users who are officially Instructors
        IList<ApplicationUser> instructors =
            await userManager.GetUsersInRoleAsync("Instructor");

        viewModel.InstructorsList = instructors.Select(i => new SelectListItem
        {
            Value = i.Id,
            Text = $"{i.FirstName} {i.LastName}"
        }).ToList();

        // Populate static dropdowns for the studio's operational choices
        viewModel.EventTypesList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Class", Text = "Standard Class" },
            new SelectListItem { Value = "Private", Text = "Private Lesson" },
            new SelectListItem { Value = "Comp Group 1", Text = "Comp Group 1" },
            new SelectListItem { Value = "Comp Group 2", Text = "Comp Group 2" },
            new SelectListItem { Value = "Comp Group 3", Text = "Comp Group 3" },
            new SelectListItem { Value = "Comp Group 4", Text = "Comp Group 4" },
            new SelectListItem { Value = "Comp Group 5", Text = "Comp Group 5" },
            new SelectListItem { Value = "Rehearsal", Text = "Rehearsal" }
        };

        viewModel.RoomsList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Main Studio", Text = "Main Studio" },
            new SelectListItem { Value = "Upstairs", Text = "Upstairs" }
        };

        return View(viewModel);
    }

    // POST: /Director/CreateEvent
    /// <summary>
    /// Handles the creation of a new studio event by processing submitted form data
    /// and saving the event to the database if the provided data is valid.
    /// </summary>
    /// <param name="model">
    /// The view model containing details of the event to be created, including its title,
    /// description, event type, start and end time, room, capacity, and instructor.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the "ManageUsers" view upon successful event creation.
    /// If the model validation fails, it returns the same view with reloaded dropdown values.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateEvent(CreateStudioEventViewModel model)
    {
        if (ModelState.IsValid)
        {
            StudioEvent newEvent = new StudioEvent
            {
                Title = model.Title,
                Description = model.Description,
                EventType = model.EventType,
                StartTime = model.StartTime,
                EndTime = model.EndTime,
                Room = model.Room,
                Capacity = model.Capacity,
                InstructorId = model.InstructorId
            };

            context.StudioEvents.Add(newEvent);
            await context.SaveChangesAsync();

            // Send the boss back to the dashboard once the event is saved
            return RedirectToAction("ManageUsers");
        }

        // If validation fails, we MUST reload the dropdowns 
        // to prevent the view from crashing
        IList<ApplicationUser> instructors =
            await userManager.GetUsersInRoleAsync("Instructor");

        model.InstructorsList = instructors.Select(i => new SelectListItem
        {
            Value = i.Id,
            Text = $"{i.FirstName} {i.LastName}"
        }).ToList();

        model.EventTypesList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Class", Text = "Standard Class" },
            new SelectListItem { Value = "Private", Text = "Private Lesson" },
            new SelectListItem { Value = "Comp Group 1", Text = "Comp Group 1" },
            new SelectListItem { Value = "Comp Group 2", Text = "Comp Group 2" },
            new SelectListItem { Value = "Comp Group 3", Text = "Comp Group 3" },
            new SelectListItem { Value = "Comp Group 4", Text = "Comp Group 4" },
            new SelectListItem { Value = "Comp Group 5", Text = "Comp Group 5" },
            new SelectListItem { Value = "Rehearsal", Text = "Rehearsal" }
        };

        model.RoomsList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Main Studio", Text = "Main Studio" },
            new SelectListItem { Value = "Studio B", Text = "Studio B" },
            new SelectListItem { Value = "Studio C", Text = "Studio C" }
        };

        return View(model);
    }

    // GET: /Director/CreateClass
    /// <summary>
    /// Displays the form for creating a new dance class and prepares the available instructor list for selection.
    /// </summary>
    /// <return>
    /// An IActionResult containing the create class view.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> CreateClass()
    {
        // Fetch all users specifically assigned to the Instructor role
        var instructors = await userManager.GetUsersInRoleAsync("Instructor");

        ViewBag.Instructors = new SelectList(
            instructors.Select(i => new { i.Id, FullName = i.FirstName + " " + i.LastName })
                .OrderBy(i => i.FullName),
            "Id", "FullName");

        // FIX: Just return the empty View. ASP.NET will handle the empty form bindings automatically!
        return View();
    }

    // POST: /Director/CreateClass
    /// <summary>
    /// Creates a new dance class and saves up to three associated class images when the submitted model is valid.
    /// </summary>
    /// <param name="model">
    /// The dance class information to create, including instructor assignment and class details.
    /// </param>
    /// <param name="image1">
    /// The first optional image file to associate with the dance class.
    /// </param>
    /// <param name="image2">
    /// The second optional image file to associate with the dance class.
    /// </param>
    /// <param name="image3">
    /// The third optional image file to associate with the dance class.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the user management view after successful creation, or returns the class creation view with validation errors and instructor options when the submitted model is invalid.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateClass(DanceClass model, IFormFile? image1, IFormFile? image2,
        IFormFile? image3)
    {
        // Strip navigation properties so ModelState doesn't fail
        ModelState.Remove(nameof(model.Instructor));
        ModelState.Remove(nameof(model.Enrollments));

        if (ModelState.IsValid)
        {
            // Process and save the images before saving to the database
            model.ImageUrl1 = await SaveClassImageAsync(image1);
            model.ImageUrl2 = await SaveClassImageAsync(image2);
            model.ImageUrl3 = await SaveClassImageAsync(image3);

            context.DanceClasses.Add(model);
            await context.SaveChangesAsync();
            return RedirectToAction(nameof(ManageUsers));
        }

        // Repopulate dropdown if validation fails
        var instructors = await userManager.GetUsersInRoleAsync("Instructor");
        ViewBag.Instructors = new SelectList(
            instructors.Select(i => new { i.Id, FullName = i.FirstName + " " + i.LastName })
                       .OrderBy(i => i.FullName),
            "Id", "FullName", model.InstructorId);

        return View(model);
    }

    // POST: /Director/DeleteEvent
    /// <summary>
    /// Deletes a specified studio event based on its unique identifier.
    /// </summary>
    /// <param name="eventId">
    /// The unique identifier of the studio event to be deleted.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the ManageUsers view after the event
    /// is deleted or if the event is not found.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEvent(int eventId)
    {
        // Find the event in the database
        StudioEvent? eventToDelete = await context.StudioEvents.FindAsync(eventId);

        if (eventToDelete != null)
        {
            // Remove it and save changes
            context.StudioEvents.Remove(eventToDelete);
            await context.SaveChangesAsync();
        }

        // Refresh the dashboard
        return RedirectToAction(nameof(ManageUsers));
    }

    // GET: /Director/EditEvent/{id}
    /// <summary>
    /// Retrieves the details of a specific studio event for editing.
    /// </summary>
    /// <param name="id">
    /// The unique identifier of the studio event to be edited.
    /// </param>
    /// <return>
    /// An IActionResult that renders a view populated with the studio event's details
    /// and associated dropdown lists for editing the event.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> EditEvent(int id)
    {
        StudioEvent? studioEvent = await context.StudioEvents.FindAsync(id);

        if (studioEvent == null)
        {
            return NotFound(); // Failsafe if the event was already deleted
        }

        EditStudioEventViewModel viewModel = new EditStudioEventViewModel
        {
            Id = studioEvent.Id,
            Title = studioEvent.Title,
            Description = studioEvent.Description,
            EventType = studioEvent.EventType,
            StartTime = studioEvent.StartTime,
            EndTime = studioEvent.EndTime,
            Room = studioEvent.Room,
            Capacity = studioEvent.Capacity,
            InstructorId = studioEvent.InstructorId
        };

        // Load the dropdown lists
        IList<ApplicationUser> instructors =
            await userManager.GetUsersInRoleAsync("Instructor");

        viewModel.InstructorsList = instructors.Select(i => new SelectListItem
        {
            Value = i.Id,
            Text = $"{i.FirstName} {i.LastName}"
        }).ToList();

        viewModel.EventTypesList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Class", Text = "Standard Class" },
            new SelectListItem { Value = "Private", Text = "Private Lesson" },
            new SelectListItem { Value = "Comp Group 1", Text = "Comp Group 1" },
            new SelectListItem { Value = "Comp Group 2", Text = "Comp Group 2" },
            new SelectListItem { Value = "Comp Group 3", Text = "Comp Group 3" },
            new SelectListItem { Value = "Comp Group 4", Text = "Comp Group 4" },
            new SelectListItem { Value = "Comp Group 5", Text = "Comp Group 5" },
            new SelectListItem { Value = "Rehearsal", Text = "Rehearsal" }
        };

        viewModel.RoomsList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Main Studio", Text = "Main Studio" },
            new SelectListItem { Value = "Upstairs", Text = "Upstairs" }
        };

        return View(viewModel);
    }

    // POST: /Director/EditEvent/{id}
    /// <summary>
    /// Updates an existing studio event using the submitted event details.
    /// </summary>
    /// <param name="id">
    /// The identifier of the studio event to update.
    /// </param>
    /// <param name="model">
    /// The view model containing the updated studio event information.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the user management view when the update succeeds,
    /// returns NotFound when the event identifier is invalid or the event cannot be found,
    /// or returns the edit view with validation errors and required selection lists when the model is invalid.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditEvent(int id, EditStudioEventViewModel model)
    {
        // Security check to ensure the URL ID matches the form ID
        if (id != model.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            StudioEvent? eventToUpdate = await context.StudioEvents.FindAsync(id);

            if (eventToUpdate == null)
            {
                return NotFound();
            }

            // Apply the updated values
            eventToUpdate.Title = model.Title;
            eventToUpdate.Description = model.Description;
            eventToUpdate.EventType = model.EventType;
            eventToUpdate.StartTime = model.StartTime;
            eventToUpdate.EndTime = model.EndTime;
            eventToUpdate.Room = model.Room;
            eventToUpdate.Capacity = model.Capacity;
            eventToUpdate.InstructorId = model.InstructorId;

            await context.SaveChangesAsync();

            // Kick back to the dashboard to see the updated schedule
            return RedirectToAction(nameof(ManageUsers));
        }

        // If validation fails, reload those dropdowns so the view doesn't crash
        IList<ApplicationUser> instructors =
            await userManager.GetUsersInRoleAsync("Instructor");

        model.InstructorsList = instructors.Select(i => new SelectListItem
        {
            Value = i.Id,
            Text = $"{i.FirstName} {i.LastName}"
        }).ToList();

        model.EventTypesList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Class", Text = "Standard Class" },
            new SelectListItem { Value = "Private", Text = "Private Lesson" },
            new SelectListItem { Value = "Comp Group 1", Text = "Comp Group 1" },
            new SelectListItem { Value = "Comp Group 2", Text = "Comp Group 2" },
            new SelectListItem { Value = "Comp Group 3", Text = "Comp Group 3" },
            new SelectListItem { Value = "Comp Group 4", Text = "Comp Group 4" },
            new SelectListItem { Value = "Comp Group 5", Text = "Comp Group 5" },
            new SelectListItem { Value = "Rehearsal", Text = "Rehearsal" }
        };

        model.RoomsList = new List<SelectListItem>
        {
            new SelectListItem { Value = "Main Studio", Text = "Main Studio" },
            new SelectListItem { Value = "Upstairs", Text = "Upstairs" }
        };

        return View(model);
    }

    //GET/PayrollReview
    /// <summary>
    /// Retrieves a view displaying a summary of payroll activity for instructors within a specified date range.
    /// The default date range is the last 14 days if no dates are provided.
    /// </summary>
    /// <param name="startDate">The beginning of the date range for filtering payroll data. If null, defaults to 14 days prior today.</param>
    /// <param name="endDate">The end of the date range for filtering payroll data. If null, defaults to today.</param>
    /// <return>
    /// An IActionResult containing a view of the payroll review, presenting instructor time logs filtered by the specified date range.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> PayrollReview(DateTime? startDate, DateTime? endDate)
    {
        // Default to the last 14 days if no custom dates are provided
        DateTime start = startDate ?? DateTime.Today.AddDays(-14);
        DateTime end = endDate ?? DateTime.Today;

        PayrollReviewViewModel viewModel = new PayrollReviewViewModel
        {
            StartDate = start,
            EndDate = end
        };

        // Fetch logs within the date range, include the Instructor Data so we have their names
        // Assumes your DbSet in ApplicationDBContext is named InstructorTimeLogs
        viewModel.TimeLogs = await context.InstructorTimeLogs
            .Include(t => t.Instructor)
            .Where(t => t.Date >= start && t.Date <= end)
            .OrderByDescending(t => t.Date)
            .ThenBy(t => t.Instructor!.LastName)
            .ToListAsync();

        return View(viewModel);
    }

    //GET
    /// <summary>
    /// Exports payroll data for instructors to a CSV file within the specified date range.
    /// </summary>
    /// <param name="startDate">
    /// The start date of the payroll period. If null, defaults to 14 days before today's date.
    /// </param>
    /// <param name="endDate">
    /// The end date of the payroll period. If null, defaults to today's date.
    /// </param>
    /// <returns>
    /// A CSV file containing payroll information for instructors, including date, instructor name, hours worked, notes, status, and a summary of total hours.
    /// </returns>
    [HttpGet]
    public async Task<IActionResult> ExportPayrollCsv(DateTime? startDate, DateTime? endDate)
    {
        DateTime start = startDate ?? DateTime.Today.AddDays(-14);
        DateTime end = endDate ?? DateTime.Today;

        var logs = await context.InstructorTimeLogs
            .Include(t => t.Instructor)
            .Where(t => t.Date >= start && t.Date <= end)
            .OrderByDescending(t => t.Date)
            .ThenBy(t => t.Instructor!.LastName)
            .ToListAsync();

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("Date,Instructor,Hours,Notes,Status");

        foreach (var log in logs)
        {
            string instructorName = log.Instructor != null
                ? $"{log.Instructor.FirstName} {log.Instructor.LastName}"
                : "Unknown";

            // Escape quotes and commas in the description just in case
            string safeNotes = $"\"{log.Description?.Replace("\"", "\"\"")}\"";
            string status = log.IsApproved ? "Approved" : "Pending";

            builder.AppendLine($"{log.Date.ToShortDateString()},{instructorName},{log.Hours:0.00},{safeNotes},{status}");
        }

        // Add a total row at the bottom
        decimal totalHours = logs.Sum(l => l.Hours);
        builder.AppendLine($",TOTAL HOURS,{totalHours:0.00},,");

        return File(System.Text.Encoding.UTF8.GetBytes(builder.ToString()), "text/csv", $"Payroll_{start:yyyyMMdd}_to_{end:yyyyMMdd}.csv");
    }

    // GET: /Director/Messages
    /// <summary>
    /// Retrieves a collection of messages for the currently authenticated user,
    /// including both received messages (inbox) and sent messages.
    /// </summary>
    /// <returns>
    /// An IActionResult containing a view with a MessagesViewModel.
    /// The model contains two collections:
    /// 1. 'Inbox' - Messages received by the user or sent studio-wide.
    /// 2. 'Sent' - Messages sent by the user.
    /// </returns>
    [HttpGet]
    public async Task<IActionResult> Messages()
    {
        string? currentUserId = userManager.GetUserId(User);

        if (currentUserId == null)
        {
            return NotFound("User not authenticated.");
        }

        MessagesViewModel viewModel = new MessagesViewModel();

        // INBOX: Messages directed to you specifically, or studio-wide blasts (ReceiverId is null)
        viewModel.Inbox = await context.StudioMessages
            .Include(m => m.Sender)
            .Where(m => m.ReceiverId == currentUserId || m.ReceiverId == null)
            .OrderByDescending(m => m.SentAt)
            .ToListAsync();

        // SENT: Messages where you are the sender
        viewModel.Sent = await context.StudioMessages
            .Include(m => m.Receiver)
            .Where(m => m.SenderId == currentUserId)
            .OrderByDescending(m => m.SentAt)
            .ToListAsync();

        return View(viewModel);
    }

    // GET: /Director/ComposeMessage
    /// <summary>
    /// Displays a form for composing a message, allowing the selection of a recipient
    /// from a list of users or targeting a studio-wide broadcast.
    /// </summary>
    /// <return>
    /// An IActionResult containing a view with a pre-populated ComposeMessageViewModel,
    /// including the list of users sorted alphabetically by last name.
    /// </return>
    [HttpGet]
    public IActionResult ComposeMessage()
    {
        ComposeMessageViewModel viewModel = new ComposeMessageViewModel();

        // Fetch all users and sort them alphabetically by last name for the dropdown
        var allUsers = userManager.Users.OrderBy(u => u.LastName).ToList();

        viewModel.UsersList = allUsers.Select(u => new SelectListItem
        {
            Value = u.Id,
            Text = $"{u.FirstName} {u.LastName} ({u.Email})"
        }).ToList();

        return View(viewModel);
    }

    //POST /Director/ComposeMessage
    /// <summary>
    /// Sends a message from the currently logged-in Director to a specified user
    /// or broadcasts it to all users if no recipient is specified.
    /// </summary>
    /// <param name="model">
    /// An instance of ComposeMessageViewModel containing the message details,
    /// such as recipient, subject, and body, as well as a list of potential recipients.
    /// </param>
    /// <returns>
    /// An IActionResult that redirects to the ManageUsers view upon successful message sending,
    /// or re-displays the ComposeMessage view with validation errors and updated user list if validation fails.
    /// </returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ComposeMessage(ComposeMessageViewModel model)
    {
        if (ModelState.IsValid)
        {
            // Get the currently logged-in Director's ID
            string? senderId = userManager.GetUserId(User);

            if (senderId != null)
            {
                StudioMessage newMessage = new StudioMessage
                {
                    SenderId = senderId,

                    // If ReceiverId is null, it acts as a studio blast
                    ReceiverId = model.ReceiverId,
                    Subject = model.Subject,
                    Body = model.Body,
                    SentAt = DateTime.Now,
                    IsRead = false
                };

                context.StudioMessages.Add(newMessage);
                await context.SaveChangesAsync();

                // Kick back to the dashboard once the message flies
                return RedirectToAction(nameof(ManageUsers));
            }
        }

        // If validation fails, reload the dropdown so the view doesn't crash
        var allUsers = userManager.Users.OrderBy(u => u.LastName).ToList();

        model.UsersList = allUsers.Select(u => new SelectListItem
        {
            Value = u.Id,
            Text = $"{u.FirstName} {u.LastName} ({u.Email})"
        }).ToList();

        return View(model);
    }

    // POST: /Director/RunMonthlyBilling
    /// <summary>
    /// Generates monthly tuition invoices for all parent profiles with billable dancer enrollments.
    /// </summary>
    /// <return>
    /// An IActionResult that redirects to the user management view after creating pending invoices
    /// and storing a success message with the number of invoices generated.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RunMonthlyBilling()
    {
        // Fetch all parents with their dancers and enrollments
        List<ParentProfile> parents = await context.ParentProfiles
            .Include(p => p.Dancers)
                .ThenInclude(d => d.Enrollments)
                    .ThenInclude(e => e.DanceClass)
            .ToListAsync();

        int invoicesGenerated = 0;
        DateTime billingDate = DateTime.Now;
        string tuitionDescription = $"Tuition - {billingDate:MMMM yyyy}";
        HashSet<string> billedParentIds = (await context.Invoices
                .Where(invoice => invoice.Description == tuitionDescription)
                .Select(invoice => invoice.UserId)
                .ToListAsync())
            .ToHashSet(StringComparer.Ordinal);

        // Loop through each parent and run the engine
        foreach (ParentProfile parent in parents)
        {
            List<Dancer> familyDancers = parent.Dancers.ToList();

            if (billedParentIds.Contains(parent.UserId))
            {
                continue;
            }

            decimal monthlyTuition = tuitionService.CalculateMonthlyTuition(
                parent,
                familyDancers);

            if (monthlyTuition > 0)
            {
                // Create the Ledger Entry / Invoice for this month
                Invoice newInvoice = new Invoice
                {
                    UserId = parent.UserId, // Links to Identity ApplicationUser
                    Amount = monthlyTuition,
                    Description = tuitionDescription,
                    CreatedDate = billingDate,
                    DueDate = billingDate.AddDays(15), // Gives them 15 days to pay
                    Status = "Pending"
                };

                context.Invoices.Add(newInvoice);
                billedParentIds.Add(parent.UserId);
                invoicesGenerated++;
            }
        }

        // Save all new invoices to the database in one shot
        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"Generated {invoicesGenerated} invoices for {billingDate:MMMM}.";

        return RedirectToAction(nameof(ManageUsers));
    }

    // GET: /Director/CostumeManagement
    /// <summary>
    /// Retrieves costume orders for director review, including related dancer and dance class information.
    /// </summary>
    /// <return>
    /// An IActionResult containing a view with the costume orders ordered by expected delivery date.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> CostumeManagement()
    {
        List<CostumeOrder> orders = await context.CostumeOrders
            .Include(c => c.Dancer)
            .Include(c => c.DanceClass)
            .OrderBy(c => c.ExpectedDeliveryDate)
            .ToListAsync();

        return View(orders);
    }

    // GET: /Director/EditDancer/{id}
    /// <summary>
    /// Retrieves the dancer with the specified identifier for editing.
    /// </summary>
    /// <param name="id">
    /// The unique identifier of the dancer to edit.
    /// </param>
    /// <return>
    /// An IActionResult containing the edit view for the matching dancer, or a NotFound result if no dancer exists with the specified identifier.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> EditDancer(int id)
    {
        Dancer? dancer = await context.Dancers.FindAsync(id);

        if (dancer == null)
        {
            return NotFound();
        }

        return View(dancer);
    }

    // POST: /Director/EditDancer/{id}
    /// <summary>
    /// Updates an existing dancer record and saves the submitted dancer information.
    /// </summary>
    /// <param name="id">
    /// The identifier of the dancer record to edit.
    /// </param>
    /// <param name="model">
    /// The dancer data submitted for the update.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the costume management dashboard when the update succeeds, returns the edit view when validation fails, or returns NotFound when the route identifier does not match the submitted dancer record.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditDancer(int id, Dancer model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            context.Update(model);
            await context.SaveChangesAsync();

            // Send them back to the Costume Management dashboard after saving sizes
            return RedirectToAction(nameof(CostumeManagement));
        }

        return View(model);
    }

    // GET: /Director/DancerRoster
    /// <summary>
    /// Retrieves the dancer roster, including parent information, ordered by dancer last name and first name.
    /// </summary>
    /// <return>
    /// An IActionResult containing a view with the full list of dancers and their associated parent profiles.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> DancerRoster()
    {
        List<Dancer> dancers = await context.Dancers
            .Include(d => d.Parent)
            .OrderBy(d => d.LastName)
            .ThenBy(d => d.FirstName)
            .ToListAsync();

        return View(dancers);
    }

    // GET: /Director/CreateCostumeOrder
    /// <summary>
    /// Displays the form for creating a new costume order, including available dancers and dance classes for selection.
    /// </summary>
    /// <return>
    /// An IActionResult containing the costume order creation view initialized with a new CostumeOrder model.
    /// </return>
    [HttpGet]
    public async Task<IActionResult> CreateCostumeOrder()
    {
        // Prep dropdown data for Dancers (FullName) and Classes
        var dancers = await context.Dancers
            .Select(d => new { d.Id, FullName = d.FirstName + " " + d.LastName })
            .OrderBy(d => d.FullName)
            .ToListAsync();

        ViewBag.Dancers = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
            dancers, "Id", "FullName");

        ViewBag.Classes = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
            await context.DanceClasses.OrderBy(c => c.ClassName).ToListAsync(),
            "Id", "ClassName");

        return View(new CostumeOrder());
    }

    // POST: /Director/CreateCostumeOrder
    /// <summary>
    /// Creates a costume order from the submitted model and saves it when validation succeeds.
    /// </summary>
    /// <param name="model">
    /// The costume order data containing the selected dancer and dance class.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to costume management when the order is saved,
    /// or returns the view with validation details and restored selection lists when validation fails.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCostumeOrder(CostumeOrder model)
    {
        // Ignore navigation properties so ModelState doesn't fail validation
        ModelState.Remove(nameof(model.Dancer));
        ModelState.Remove(nameof(model.DanceClass));

        if (ModelState.IsValid)
        {
            context.CostumeOrders.Add(model);
            await context.SaveChangesAsync();
            return RedirectToAction(nameof(CostumeManagement));
        }

        // Repopulate dropdowns if validation fails
        var dancers = await context.Dancers
            .Select(d => new { d.Id, FullName = d.FirstName + " " + d.LastName })
            .OrderBy(d => d.FullName)
            .ToListAsync();

        ViewBag.Dancers = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
            dancers, "Id", "FullName", model.DancerId);

        ViewBag.Classes = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(
            await context.DanceClasses.OrderBy(c => c.ClassName).ToListAsync(),
            "Id", "ClassName", model.DanceClassId);

        return View(model);
    }

    // POST: /Director/SendInvoiceReminders
    /// <summary>
    /// Dispatches SMS and Email due-date reminders for all unpaid
    /// invoices currently in the system.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendInvoiceReminders()
    {
        List<Invoice> unpaidInvoices = await context.Invoices
            .Include(i => i.User)
            .Where(i => i.Status != "Paid")
            .ToListAsync();

        int remindersSent = 0;

        foreach (Invoice invoice in unpaidInvoices)
        {
            ParentProfile? parent = await context.ParentProfiles
                .FirstOrDefaultAsync(p => p.UserId == invoice.UserId);

            string email = invoice.User?.Email ?? "";
            string phone = parent?.PrimaryPhone ?? "";
            string firstName =
                parent?.FirstName ?? invoice.User?.FirstName ?? "Parent";

            await notificationService.SendInvoiceDueReminderAsync(
                email,
                phone,
                firstName,
                invoice.Amount,
                invoice.DueDate);

            remindersSent++;
        }

        TempData["SuccessMessage"] =
            $"Sent {remindersSent} invoice due-date reminder(s) " +
            "via SMS & Email.";

        return RedirectToAction(nameof(ManageUsers));
    }

    // POST: /Director/SendClosureAlert
    /// <summary>
    /// Sends an emergency studio closure alert to all parent profiles and creates a portal blast message for the Family Hub.
    /// </summary>
    /// <param name="closureReason">
    /// The reason for the studio closure to include in the alert message.
    /// </param>
    /// <param name="closureDate">
    /// The date of the studio closure.
    /// </param>
    /// <return>
    /// An IActionResult that redirects to the user management view after sending the alert, or redirects with an error message if the closure reason is missing.
    /// </return>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendClosureAlert(
        string closureReason,
        DateTime closureDate)
    {
        if (string.IsNullOrWhiteSpace(closureReason))
        {
            TempData["ErrorMessage"] =
                "Please provide a reason for the studio closure.";
            return RedirectToAction(nameof(ManageUsers));
        }

        List<ParentProfile> parents = await context.ParentProfiles
            .Include(p => p.User)
            .ToListAsync();

        await notificationService.SendStudioClosureAlertAsync(
            parents,
            closureReason,
            closureDate);

        // Also post a Studio Blast so it shows inside Family Hub
        string? directorId = userManager.GetUserId(User);
        if (directorId != null)
        {
            StudioMessage blast = new StudioMessage
            {
                SenderId = directorId,
                ReceiverId = null,
                Subject =
                    $"URGENT: Studio Closure ({closureDate:MMM dd})",
                Body = closureReason,
                SentAt = DateTime.Now,
                IsRead = false
            };

            context.StudioMessages.Add(blast);
            await context.SaveChangesAsync();
        }

        TempData["SuccessMessage"] =
            $"Emergency closure alert sent to {parents.Count} " +
            "families via SMS, Email, and Portal Blast.";

        return RedirectToAction(nameof(ManageUsers));
    }

    /// <summary>
    /// Saves an uploaded class image file to the class images directory and returns its relative URL.
    /// </summary>
    /// <param name="file">
    /// The uploaded image file to save. If null or empty, no file is saved.
    /// </param>
    /// <return>
    /// A relative URL for the saved image file, or null if no valid file was provided.
    /// </return>
    private async Task<string?> SaveClassImageAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) return null;

        // Find wwwroot/images/classes
        string uploadsFolder = Path.Combine(webHostEnvironment.WebRootPath, "images", "classes");

        // Safety check: Create the folder if it doesn't exist yet
        Directory.CreateDirectory(uploadsFolder);

        // Generate a unique filename using a GUID
        string uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(file.FileName);
        string filePath = Path.Combine(uploadsFolder, uniqueFileName);

        // Save the file to the hard drive
        using (var fileStream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(fileStream);
        }

        // Return the relative URL string to save to SQL Server
        return "/images/classes/" + uniqueFileName;
    }

    //POST
    /// <summary>
    /// 
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptCompTeam(int id)
    {
        Dancer? dancer = await context.Dancers.FindAsync(id);
        if (dancer == null)
        {
            return NotFound();
        }

        dancer.IsCompetitionTeamInvited = true;
        dancer.CompetitionTeamAcceptedByDirector = true;
        await context.SaveChangesAsync();

        TempData["SuccessMessage"] = $"{dancer.FullName} Welcome to the Competition Team!";
        return RedirectToAction(nameof(DancerRoster));
    }
    
    /// <summary>
    /// Loads instructors, class assignments, and payroll hour totals
    /// into a ManageInstructorsViewModel for the Director hub.
    /// </summary>
    private async Task<ManageInstructorsViewModel>
        BuildManageInstructorsViewModelAsync(
            InstructorInputModel? newInstructor = null,
            LogInstructorHoursInputModel? newTimeLog = null)
    {
        // Fetch all users in the Instructor role
        IList<ApplicationUser> instructors =
            await userManager.GetUsersInRoleAsync("Instructor");

        List<ApplicationUser> orderedInstructors = instructors
            .OrderBy(i => i.LastName)
            .ThenBy(i => i.FirstName)
            .ToList();

        // Fetch all dance classes with their assigned instructors
        List<DanceClass> allClasses = await context.DanceClasses
            .Include(c => c.Instructor)
            .OrderBy(c => c.ClassName)
            .ToListAsync();

        // Fetch all logged instructor hours for payroll summaries
        List<InstructorTimeLog> allLogs =
            await context.InstructorTimeLogs.ToListAsync();

        List<ClassAssignmentItem> classItems = allClasses
            .Select(c => new ClassAssignmentItem
            {
                ClassId = c.Id,
                ClassName = c.ClassName,
                ScheduleText = FormatClassSchedule(c),
                InstructorId = c.InstructorId,
                InstructorName = c.Instructor != null
                    ? $"{c.Instructor.FirstName} {c.Instructor.LastName}"
                    : "Unassigned"
            })
            .ToList();

        List<InstructorSummaryItem> summaries =
            new List<InstructorSummaryItem>();

        foreach (ApplicationUser inst in orderedInstructors)
        {
            List<InstructorTimeLog> instLogs = allLogs
                .Where(t => t.InstructorId == inst.Id)
                .ToList();

            List<ClassAssignmentItem> instClasses = classItems
                .Where(c => c.InstructorId == inst.Id)
                .ToList();

            summaries.Add(new InstructorSummaryItem
            {
                InstructorId = inst.Id,
                FullName = $"{inst.FirstName} {inst.LastName}",
                Email = inst.Email ?? string.Empty,
                PhoneNumber = inst.PhoneNumber,
                PendingHours = instLogs
                    .Where(t => !t.IsApproved)
                    .Sum(t => t.Hours),
                ApprovedHours = instLogs
                    .Where(t => t.IsApproved)
                    .Sum(t => t.Hours),
                TimeLogCount = instLogs.Count,
                AssignedClasses = instClasses
            });
        }

        List<SelectListItem> instructorOptions = orderedInstructors
            .Select(i => new SelectListItem
            {
                Value = i.Id,
                Text = $"{i.FirstName} {i.LastName}"
            })
            .ToList();

        return new ManageInstructorsViewModel
        {
            Instructors = summaries,
            AllClasses = classItems,
            InstructorOptions = instructorOptions,
            TotalPendingHours = summaries.Sum(s => s.PendingHours),
            TotalApprovedHours = summaries.Sum(s => s.ApprovedHours),
            UnassignedClassCount = classItems
                .Count(c => string.IsNullOrEmpty(c.InstructorId)),
            NewInstructor = newInstructor ?? new InstructorInputModel(),
            NewTimeLog = newTimeLog ?? new LogInstructorHoursInputModel()
        };
    }

    /// <summary>
    /// Formats a DanceClass day and TimeSpan window for display.
    /// </summary>
    private static string FormatClassSchedule(DanceClass danceClass)
    {
        string day = string.IsNullOrWhiteSpace(danceClass.DayOfWeek)
            ? "TBD"
            : danceClass.DayOfWeek;

        string start = DateTime.Today
            .Add(danceClass.StartTime)
            .ToString("h:mm tt");

        string end = DateTime.Today
            .Add(danceClass.EndTime)
            .ToString("h:mm tt");

        return $"{day} {start} - {end}";
    }

    // GET: /Director/ManageInstructors
    /// <summary>
    /// Displays the Director's Manage Instructors hub view.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ManageInstructors()
    {
        ManageInstructorsViewModel viewModel =
            await BuildManageInstructorsViewModelAsync();

        return View(viewModel);
    }
    
    // POST: /Director/AddInstructor
    /// <summary>
    /// Creates a new user account and assigns the Instructor role.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddInstructor(
        [Bind(Prefix = "NewInstructor")] InstructorInputModel input)
    {
        if (!ModelState.IsValid)
        {
            ManageInstructorsViewModel invalidVm =
                await BuildManageInstructorsViewModelAsync(
                    newInstructor: input);

            return View("ManageInstructors", invalidVm);
        }

        string trimmedEmail = input.Email.Trim();
        ApplicationUser? existingUser =
            await userManager.FindByEmailAsync(trimmedEmail);

        if (existingUser != null)
        {
            ModelState.AddModelError(
                "NewInstructor.Email",
                "An account with that email already exists.");

            ManageInstructorsViewModel dupVm =
                await BuildManageInstructorsViewModelAsync(
                    newInstructor: input);

            return View("ManageInstructors", dupVm);
        }

        ApplicationUser newUser = new ApplicationUser
        {
            UserName = trimmedEmail,
            Email = trimmedEmail,
            FirstName = input.FirstName.Trim(),
            LastName = input.LastName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(input.PhoneNumber)
                ? null
                : input.PhoneNumber.Trim(),
            EmailConfirmed = true,
            AccountStatus = "Approved"
        };

        IdentityResult createResult =
            await userManager.CreateAsync(newUser, input.TemporaryPassword);

        if (!createResult.Succeeded)
        {
            foreach (IdentityError error in createResult.Errors)
            {
                ModelState.AddModelError(
                    "NewInstructor.TemporaryPassword",
                    error.Description);
            }

            ManageInstructorsViewModel failedVm =
                await BuildManageInstructorsViewModelAsync(
                    newInstructor: input);

            return View("ManageInstructors", failedVm);
        }

        await userManager.AddToRoleAsync(newUser, "Instructor");

        TempData["SuccessMessage"] =
            $"Added instructor {newUser.FirstName} {newUser.LastName}.";

        return RedirectToAction(nameof(ManageInstructors));
    }

    // POST: /Director/RemoveInstructor
    /// <summary>
    /// Unassigns an instructor's classes and deletes or deactivates
    /// the account without breaking historical payroll records.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveInstructor(string instructorId)
    {
        ApplicationUser? instructor =
            await userManager.FindByIdAsync(instructorId);

        if (instructor == null)
        {
            TempData["ErrorMessage"] = "Instructor account not found.";
            return RedirectToAction(nameof(ManageInstructors));
        }

        // Unassign any dance classes currently linked to this instructor
        List<DanceClass> assignedClasses = await context.DanceClasses
            .Where(c => c.InstructorId == instructorId)
            .ToListAsync();

        foreach (DanceClass danceClass in assignedClasses)
        {
            danceClass.InstructorId = null;
        }

        await context.SaveChangesAsync();

        // Remove the Instructor role first
        await userManager.RemoveFromRoleAsync(instructor, "Instructor");

        bool hasTimeLogs = await context.InstructorTimeLogs
            .AnyAsync(t => t.InstructorId == instructorId);

        IList<string> remainingRoles =
            await userManager.GetRolesAsync(instructor);

        string fullName = $"{instructor.FirstName} {instructor.LastName}";

        // Hard delete only when there is no payroll history or other role
        if (!hasTimeLogs && remainingRoles.Count == 0)
        {
            try
            {
                IdentityResult deleteResult =
                    await userManager.DeleteAsync(instructor);

                if (deleteResult.Succeeded)
                {
                    TempData["SuccessMessage"] =
                        $"Deleted instructor {fullName} and unassigned " +
                        $"{assignedClasses.Count} class(es).";

                    return RedirectToAction(nameof(ManageInstructors));
                }
            }
            catch (DbUpdateException)
            {
                // Fall back to deactivation if another table references it
            }
        }

        // Deactivate standalone accounts while preserving payroll history
        if (remainingRoles.Count == 0)
        {
            instructor.AccountStatus = "Inactive";
            instructor.LockoutEnabled = true;
            instructor.LockoutEnd = DateTimeOffset.MaxValue;
            await userManager.UpdateAsync(instructor);
        }

        TempData["SuccessMessage"] =
            $"Removed Instructor access for {fullName} and preserved " +
            "historical records.";

        return RedirectToAction(nameof(ManageInstructors));
    }
    
    // POST: /Director/AssignClassToInstructor
    /// <summary>
    /// Assigns or unassigns an instructor on a specific dance class.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignClassToInstructor(
        int classId,
        string? instructorId)
    {
        DanceClass? danceClass =
            await context.DanceClasses.FindAsync(classId);

        if (danceClass == null)
        {
            TempData["ErrorMessage"] = "Dance class not found.";
            return RedirectToAction(nameof(ManageInstructors));
        }

        if (string.IsNullOrWhiteSpace(instructorId))
        {
            danceClass.InstructorId = null;
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                $"Unassigned instructor from {danceClass.ClassName}.";

            return RedirectToAction(nameof(ManageInstructors));
        }

        ApplicationUser? instructor =
            await userManager.FindByIdAsync(instructorId);

        bool isInstructor = instructor != null &&
            await userManager.IsInRoleAsync(instructor, "Instructor");

        if (!isInstructor || instructor == null)
        {
            TempData["ErrorMessage"] =
                "Selected user is not an active instructor.";

            return RedirectToAction(nameof(ManageInstructors));
        }

        danceClass.InstructorId = instructor.Id;
        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"Assigned {instructor.FirstName} {instructor.LastName} " +
            $"to {danceClass.ClassName}.";

        return RedirectToAction(nameof(ManageInstructors));
    }

    // POST: /Director/LogInstructorHours
    /// <summary>
    /// Records a new payroll time log entry for an instructor.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LogInstructorHours(
        [Bind(Prefix = "NewTimeLog")] LogInstructorHoursInputModel input)
    {
        if (!ModelState.IsValid)
        {
            ManageInstructorsViewModel invalidVm =
                await BuildManageInstructorsViewModelAsync(
                    newTimeLog: input);

            return View("ManageInstructors", invalidVm);
        }

        ApplicationUser? instructor =
            await userManager.FindByIdAsync(input.InstructorId);

        bool isInstructor = instructor != null &&
            await userManager.IsInRoleAsync(instructor, "Instructor");

        if (!isInstructor || instructor == null)
        {
            ModelState.AddModelError(
                "NewTimeLog.InstructorId",
                "Please choose a valid instructor.");

            ManageInstructorsViewModel invalidVm =
                await BuildManageInstructorsViewModelAsync(
                    newTimeLog: input);

            return View("ManageInstructors", invalidVm);
        }

        InstructorTimeLog timeLog = new InstructorTimeLog
        {
            InstructorId = instructor.Id,
            Date = input.Date,
            Hours = input.Hours,
            Description = string.IsNullOrWhiteSpace(input.Description)
                ? null
                : input.Description.Trim(),
            IsApproved = input.IsApproved
        };

        context.InstructorTimeLogs.Add(timeLog);
        await context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"Logged {timeLog.Hours:0.##} hr(s) for " +
            $"{instructor.FirstName} {instructor.LastName}.";

        return RedirectToAction(nameof(ManageInstructors));
    }

    // POST: /Director/ApproveInstructorHours
    /// <summary>
    /// Marks all pending payroll time logs for an instructor as approved.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveInstructorHours(
        string instructorId)
    {
        List<InstructorTimeLog> pendingLogs = await context
            .InstructorTimeLogs
            .Where(t => t.InstructorId == instructorId && !t.IsApproved)
            .ToListAsync();

        if (pendingLogs.Count == 0)
        {
            TempData["ErrorMessage"] =
                "No pending payroll hours found for that instructor.";

            return RedirectToAction(nameof(ManageInstructors));
        }

        foreach (InstructorTimeLog log in pendingLogs)
        {
            log.IsApproved = true;
        }

        await context.SaveChangesAsync();

        decimal approvedTotal = pendingLogs.Sum(t => t.Hours);
        TempData["SuccessMessage"] =
            $"Approved {approvedTotal:0.##} pending payroll hour(s).";

        return RedirectToAction(nameof(ManageInstructors));
    }
}

