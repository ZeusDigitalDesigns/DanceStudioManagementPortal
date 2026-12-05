using System.Security.Claims;
using EatonvilleDanceStudio.Controllers;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Services;
using EatonvilleDanceStudio.UnitTests;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace EatonvilleDanceStudio.Tests.Controllers;

public class PrivateLessonsBotProtectionTests
{
    [Fact]
    public async Task SubmitRequest_InvalidTurnstileToken_DoesNotSendSms()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        Mock<ITurnstileValidator> turnstileValidator =
            new Mock<ITurnstileValidator>();
        turnstileValidator.Setup(validator => validator.ValidateAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        Mock<INotificationService> notificationService =
            new Mock<INotificationService>();

        DefaultHttpContext httpContext = new();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "parent-1"),
            new Claim(ClaimTypes.Role, "Parent")
        ], "test"));
        PrivateLessonsController controller = new(
            context,
            userManager.Object,
            notificationService.Object,
            turnstileValidator.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            }
        };

        IActionResult result = await controller.SubmitRequest(
            new PrivateLessonsViewModel { TurnstileToken = "invalid-token" });

        Assert.IsType<ViewResult>(result);
        notificationService.Verify(
            service => service.SendSmsAsync(
                It.IsAny<string>(),
                It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task SubmitRequest_PopulatedHoneypot_DoesNotVerifyOrSendSms()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        Mock<ITurnstileValidator> turnstileValidator =
            new Mock<ITurnstileValidator>();
        Mock<INotificationService> notificationService =
            new Mock<INotificationService>();
        PrivateLessonsController controller = new(
            context,
            userManager.Object,
            notificationService.Object,
            turnstileValidator.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        IActionResult result = await controller.SubmitRequest(
            new PrivateLessonsViewModel { Honeypot = "filled by bot" });

        Assert.IsType<RedirectToActionResult>(result);
        turnstileValidator.Verify(
            validator => validator.ValidateAsync(
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
        notificationService.Verify(
            service => service.SendSmsAsync(
                It.IsAny<string>(),
                It.IsAny<string>()),
            Times.Never);
    }
}