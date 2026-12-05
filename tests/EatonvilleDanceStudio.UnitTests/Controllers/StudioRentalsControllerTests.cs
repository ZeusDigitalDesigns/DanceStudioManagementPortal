using System.Collections.Generic;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Controllers;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.UnitTests;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;

namespace EatonvilleDanceStudio.Tests;

public class StudioRentalsControllerTests
{
    [Fact]
    public async Task Index_ValidAvailabilityRequest_SavesDirectorMessage()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        ApplicationUser director = new ApplicationUser
        {
            Id = "director-1",
            UserName = "director@example.com",
            Email = "director@example.com",
            FirstName = "Studio",
            LastName = "Director"
        };
        context.Users.Add(director);
        await context.SaveChangesAsync();

        Mock<IUserStore<ApplicationUser>> store =
            new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> userManager =
            new Mock<UserManager<ApplicationUser>>(
                store.Object,
                null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(manager => manager.GetUsersInRoleAsync("Director"))
            .ReturnsAsync(new List<ApplicationUser> { director });

        StudioRentalsController controller =
            new StudioRentalsController(context, userManager.Object)
            {
                TempData = new TempDataDictionary(
                    new DefaultHttpContext(),
                    Mock.Of<ITempDataProvider>())
            };
        StudioRentalInquiryViewModel model = new StudioRentalInquiryViewModel
        {
            RenterName = "Taylor Guest",
            RenterEmail = "taylor@example.com",
            RequestedDatesAndTimes = "Saturday afternoon",
            EventDetails = "Rehearsal"
        };

        IActionResult result = await controller.Index(model);

        Assert.IsType<RedirectToActionResult>(result);
        StudioMessage message = Assert.Single(context.StudioMessages);
        Assert.Equal(director.Id, message.ReceiverId);
        Assert.Contains("next three months", message.Body);
        Assert.Contains(model.RenterEmail, message.Body);
    }
}