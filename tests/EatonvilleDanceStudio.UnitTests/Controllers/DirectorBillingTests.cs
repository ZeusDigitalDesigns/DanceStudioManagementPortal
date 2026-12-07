using System;
using System.Reflection;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Controllers;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.UnitTests;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace EatonvilleDanceStudio.Tests;

public class DirectorBillingTests
{
    [Theory]
    [InlineData("Paid", "Unpaid")]
    [InlineData("Unpaid", "Paid")]
    public async Task ToggleCostumePaymentStatus_PersistsStatusChange(
        string currentStatus, string expectedStatus)
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        CostumeOrder order = new CostumeOrder
        {
            DancerId = 1,
            DanceClassId = 1,
            CostumeName = "Jazz Costume",
            PaymentStatus = currentStatus
        };
        context.CostumeOrders.Add(order);
        await context.SaveChangesAsync();

        DirectorController controller = CreateController(context);

        IActionResult result = await controller.ToggleCostumePaymentStatus(
            order.Id,
            "unpaid");

        RedirectToActionResult redirect =
            Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(DirectorController.ManageUsers),
            redirect.ActionName);
        Assert.Equal("unpaid", redirect.RouteValues?["costumeFilter"]);

        context.ChangeTracker.Clear();
        CostumeOrder? updated = await context.CostumeOrders.FindAsync(order.Id);
        Assert.NotNull(updated);
        Assert.Equal(expectedStatus, updated.PaymentStatus);
    }

    [Fact]
    public async Task ToggleCostumePaymentStatus_RejectsUnsupportedStatus()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        CostumeOrder order = new CostumeOrder
        {
            DancerId = 1,
            DanceClassId = 1,
            CostumeName = "Jazz Costume",
            PaymentStatus = "Pending"
        };
        context.CostumeOrders.Add(order);
        await context.SaveChangesAsync();

        DirectorController controller = CreateController(context);

        IActionResult result = await controller.ToggleCostumePaymentStatus(
            order.Id);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(
            "This costume order has an unsupported payment status.",
            controller.TempData["ErrorMessage"]);

        context.ChangeTracker.Clear();
        CostumeOrder? unchanged = await context.CostumeOrders.FindAsync(order.Id);
        Assert.NotNull(unchanged);
        Assert.Equal("Pending", unchanged.PaymentStatus);
    }

    [Fact]
    public void ToggleCostumePaymentStatus_RequiresDirectorAuthorizationAndAntiForgery()
    {
        AuthorizeAttribute? authorization = typeof(DirectorController)
            .GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal("Director", authorization?.Roles);

        MethodInfo? action = typeof(DirectorController).GetMethod(
            nameof(DirectorController.ToggleCostumePaymentStatus));
        Assert.NotNull(action);
        Assert.NotNull(action?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public async Task RunMonthlyBilling_DoesNotCreateDuplicateTuitionInvoices()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        ApplicationUser user = new ApplicationUser
        {
            Id = "billing-parent-1",
            UserName = "billing-parent@example.com",
            Email = "billing-parent@example.com",
            FirstName = "Billing",
            LastName = "Parent"
        };
        ParentProfile parent = new ParentProfile
        {
            UserId = user.Id,
            User = user,
            FirstName = user.FirstName,
            LastName = user.LastName,
            PrimaryPhone = "253-555-0100",
            EmergencyContactName = "Emergency Contact",
            EmergencyContactPhone = "253-555-0199",
            AccountStatus = "Active"
        };
        DanceClass danceClass = new DanceClass
        {
            ClassName = "Ballet Level 1",
            MonthlyCost = 125m
        };
        Dancer dancer = new Dancer
        {
            FirstName = "Test",
            LastName = "Dancer",
            DateOfBirth = DateTime.Today.AddYears(-8),
            Parent = parent
        };
        Enrollment enrollment = new Enrollment
        {
            Dancer = dancer,
            DanceClass = danceClass,
            Status = "Enrolled"
        };
        dancer.Enrollments.Add(enrollment);
        parent.Dancers.Add(dancer);

        context.Users.Add(user);
        context.ParentProfiles.Add(parent);
        context.DanceClasses.Add(danceClass);
        await context.SaveChangesAsync();

        DirectorController controller = CreateController(context);

        await controller.RunMonthlyBilling();
        await controller.RunMonthlyBilling();

        Invoice invoice = Assert.Single(await context.Invoices.ToListAsync());
        Assert.Equal(125m, invoice.Amount);
        Assert.Equal("Pending", invoice.Status);
    }

    [Fact]
    public async Task MarkInvoicePaid_OnlyProcessesPendingInvoiceOnce()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        ApplicationUser user = new ApplicationUser
        {
            Id = "billing-parent-2",
            UserName = "billing-parent-2@example.com",
            Email = "billing-parent-2@example.com",
            FirstName = "Billing",
            LastName = "Parent"
        };
        Invoice invoice = new Invoice
        {
            UserId = user.Id,
            User = user,
            Description = "Private lesson fee",
            Amount = 80m,
            DueDate = DateTime.Today.AddDays(7),
            Status = "Pending"
        };
        context.Users.Add(user);
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync();

        Mock<INotificationService> notifications =
            new Mock<INotificationService>();
        notifications.Setup(service => service.SendPaymentConfirmationAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<decimal>()))
            .Returns(Task.CompletedTask);
        DirectorController controller = CreateController(
            context,
            notifications.Object);

        Assert.NotEqual(0, invoice.Id);
        await controller.MarkInvoicePaid(invoice.Id);
        Assert.Equal("Paid", invoice.Status);
        Assert.Equal(
            "Invoice marked paid and receipt sent.",
            controller.TempData["SuccessMessage"]);
        await controller.MarkInvoicePaid(invoice.Id);

        Assert.Equal("Paid", invoice.Status);
        Assert.Equal(
            "This invoice has already been marked paid.",
            controller.TempData["ErrorMessage"]);
        notifications.Verify(service => service.SendPaymentConfirmationAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                80m),
            Times.Once);
    }

    [Fact]
    public async Task MarkInvoicePaid_RejectsUnsupportedInvoiceState()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        ApplicationUser user = new ApplicationUser
        {
            Id = "billing-parent-3",
            UserName = "billing-parent-3@example.com",
            Email = "billing-parent-3@example.com",
            FirstName = "Billing",
            LastName = "Parent"
        };
        Invoice invoice = new Invoice
        {
            UserId = user.Id,
            User = user,
            Description = "Cancelled fee",
            Amount = 25m,
            DueDate = DateTime.Today,
            Status = "Cancelled"
        };
        context.Users.Add(user);
        context.Invoices.Add(invoice);
        await context.SaveChangesAsync();

        DirectorController controller = CreateController(context);

        await controller.MarkInvoicePaid(invoice.Id);

        Assert.Equal("Cancelled", invoice.Status);
        Assert.Equal(
            "This invoice cannot be marked paid from its current status.",
            controller.TempData["ErrorMessage"]);
    }

    [Fact]
    public async Task CreateInvoice_RejectsFractionsOfACent()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(manager => manager.Users)
            .Returns(context.Users);

        DirectorController controller = new DirectorController(
            context,
            userManager.Object,
            new TuitionCalculatorService(),
            Mock.Of<IWebHostEnvironment>(),
            Mock.Of<INotificationService>())
        {
            TempData = new TempDataDictionary(
                new DefaultHttpContext(),
                Mock.Of<ITempDataProvider>())
        };

        IActionResult result = await controller.CreateInvoice(
            new CreateInvoiceViewModel
            {
                UserId = "billing-parent-4",
                Description = "Private lesson fee",
                Amount = 10.001m,
                DueDate = DateTime.Today.AddDays(7)
            });

        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Contains(
            controller.ModelState[nameof(CreateInvoiceViewModel.Amount)]!
                .Errors,
            error => error.ErrorMessage.Contains("fractions of a cent"));
        Assert.Empty(await context.Invoices.ToListAsync());
    }

    private static DirectorController CreateController(
        ApplicationDbContext context,
        INotificationService? notificationService = null)
    {
        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        UserManager<ApplicationUser> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!)
            .Object;

        DirectorController controller = new DirectorController(
            context,
            userManager,
            new TuitionCalculatorService(),
            Mock.Of<IWebHostEnvironment>(),
            notificationService ?? Mock.Of<INotificationService>());
        controller.TempData = new TempDataDictionary(
            new DefaultHttpContext(),
            Mock.Of<ITempDataProvider>());
        return controller;
    }
}