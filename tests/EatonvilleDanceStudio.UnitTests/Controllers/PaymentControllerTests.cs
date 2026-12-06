using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Controllers;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Stripe.Checkout;
using Xunit;
using EatonvilleDanceStudio.UnitTests;

namespace EatonvilleDanceStudio.Tests;

/// <summary>
/// Unit tests verifying Stripe competition fee checkout pricing and
/// idempotent ledger entry recording on payment success (#41).
/// </summary>
public class PaymentControllerTests
{
    [Fact]
    public async Task Success_CompetitionPayment_RecordsChargeAndCreditOnce()
    {
        // Arrange
        using ApplicationDbContext context =
            TestDbContextFactory.Create();
        string parentUserId = "parent-stripe-1";

        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> mockUserMgr =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);

        IOptions<StripeSettings> stripeOpts = Options.Create(
            new StripeSettings
            {
                Domain = "https://localhost:5001",
                SecretKey = "sk_test_mock",
                PublishableKey = "pk_test_mock"
            });

        Mock<IStripePaymentService> mockStripe =
            new Mock<IStripePaymentService>();
        Mock<INotificationService> mockNotify =
            new Mock<INotificationService>();

        Session paidSession = new Session
        {
            Id = "cs_test_comp_999",
            PaymentStatus = "paid",
            AmountTotal = 15000, // $150.00 in cents
            Metadata = new Dictionary<string, string>
            {
                { "UserId", parentUserId },
                { "ItemName", "Starlight - Competition Fee" },
                { "Category", "Competition" },
                { "CompetitionId", "5" }
            }
        };

        mockStripe
            .Setup(s => s.GetSessionAsync("cs_test_comp_999"))
            .ReturnsAsync(paidSession);

        PaymentController controller = new PaymentController(
            context,
            stripeOpts,
            mockUserMgr.Object,
            mockStripe.Object,
            mockNotify.Object)
        {
            TempData = new TempDataDictionary(
                new DefaultHttpContext(),
                Mock.Of<ITempDataProvider>())
        };

        // Act: Call Success twice to test anti-refresh protection
        await controller.Success("cs_test_comp_999");
        await controller.Success("cs_test_comp_999");

        // Assert: Exactly 2 entries (1 Comp charge +150, 1 Payment -150)
        // and net balance change is $0.00
        List<LedgerEntry> entries = await context.LedgerEntries
            .ToListAsync();
        Assert.Equal(2, entries.Count);

        decimal netBalance = await context.LedgerEntries
            .SumAsync(l => l.Amount);
        Assert.Equal(0m, netBalance);
    }

    [Fact]
    public async Task Checkout_ZeroBalance_DoesNotCreateCharge()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(manager => manager.GetUserId(
                It.IsAny<ClaimsPrincipal>()))
            .Returns("parent-zero-balance");
        Mock<IStripePaymentService> stripe =
            new Mock<IStripePaymentService>();
        PaymentController controller = CreateController(
            context,
            userManager.Object,
            stripe.Object);

        IActionResult result = await controller.Checkout();

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("No outstanding balance is due.",
            controller.TempData["ErrorMessage"]);
        stripe.Verify(service => service.CreateSessionAsync(
                It.IsAny<Stripe.Checkout.SessionCreateOptions>(),
                It.IsAny<Stripe.RequestOptions>()),
            Times.Never);
    }

    [Fact]
    public async Task Checkout_UsesLedgerBalanceInsteadOfSubmittedAmount()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        context.LedgerEntries.Add(new LedgerEntry
        {
            ParentId = "parent-balance",
            TransactionDate = System.DateTime.UtcNow,
            Description = "Tuition",
            Amount = 75.25m,
            Category = "Tuition"
        });
        await context.SaveChangesAsync();

        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(manager => manager.GetUserId(
                It.IsAny<ClaimsPrincipal>()))
            .Returns("parent-balance");
        Mock<IStripePaymentService> stripe =
            new Mock<IStripePaymentService>();
        long? requestedAmount = null;
        stripe.Setup(service => service.CreateSessionAsync(
                It.IsAny<Stripe.Checkout.SessionCreateOptions>(),
                It.IsAny<Stripe.RequestOptions>()))
            .Callback<Stripe.Checkout.SessionCreateOptions,
                Stripe.RequestOptions>((options, _) =>
                requestedAmount = options.LineItems[0]
                    .PriceData.UnitAmount)
            .ReturnsAsync(new Session { Url = "https://checkout.example" });
        PaymentController controller = CreateController(
            context,
            userManager.Object,
            stripe.Object);

        await controller.Checkout(amount: 0.01m);

        Assert.Equal(7525L, requestedAmount);
    }

    [Fact]
    public async Task Checkout_CompetitionUsesConfiguredRegistrationFee()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        Competition competition = new Competition
        {
            Name = "Spring Showcase",
            StartDate = System.DateTime.Today.AddMonths(2),
            RegistrationFee = 35m
        };
        context.Competitions.Add(competition);
        await context.SaveChangesAsync();

        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(manager => manager.GetUserId(
                It.IsAny<ClaimsPrincipal>()))
            .Returns("parent-competition-fee");
        Mock<IStripePaymentService> stripe =
            new Mock<IStripePaymentService>();
        long? requestedAmount = null;
        stripe.Setup(service => service.CreateSessionAsync(
                It.IsAny<Stripe.Checkout.SessionCreateOptions>(),
                It.IsAny<Stripe.RequestOptions>()))
            .Callback<Stripe.Checkout.SessionCreateOptions,
                Stripe.RequestOptions>((options, _) =>
                requestedAmount = options.LineItems[0]
                    .PriceData.UnitAmount)
            .ReturnsAsync(new Session { Url = "https://checkout.example" });
        PaymentController controller = CreateController(
            context,
            userManager.Object,
            stripe.Object);

        await controller.Checkout(
            competitionId: competition.Id,
            amount: 0.01m);

        Assert.Equal(3500L, requestedAmount);
    }

    [Fact]
    public async Task Checkout_CompetitionWithoutFee_DoesNotUseSubmittedAmount()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        Competition competition = new Competition
        {
            Name = "Spring Showcase",
            StartDate = System.DateTime.Today.AddMonths(2),
            RegistrationFee = 0m
        };
        context.Competitions.Add(competition);
        await context.SaveChangesAsync();

        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(manager => manager.GetUserId(
                It.IsAny<ClaimsPrincipal>()))
            .Returns("parent-no-competition-fee");
        Mock<IStripePaymentService> stripe =
            new Mock<IStripePaymentService>();
        PaymentController controller = CreateController(
            context,
            userManager.Object,
            stripe.Object);

        await controller.Checkout(
            competitionId: competition.Id,
            amount: 25m);

        Assert.Equal(
            "This competition does not have a payable registration fee.",
            controller.TempData["ErrorMessage"]);
        stripe.Verify(service => service.CreateSessionAsync(
                It.IsAny<Stripe.Checkout.SessionCreateOptions>(),
                It.IsAny<Stripe.RequestOptions>()),
            Times.Never);
    }

    private static PaymentController CreateController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IStripePaymentService paymentService)
    {
        PaymentController controller = new PaymentController(
            context,
            Options.Create(new StripeSettings
            {
                Domain = "https://localhost:5001",
                SecretKey = "sk_test_mock",
                PublishableKey = "pk_test_mock"
            }),
            userManager,
            paymentService,
            Mock.Of<INotificationService>());

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        controller.TempData = new TempDataDictionary(
            new DefaultHttpContext(),
            Mock.Of<ITempDataProvider>());
        return controller;
    }
}