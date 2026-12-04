using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using EatonvilleDanceStudio.Controllers;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;
using EatonvilleDanceStudio.UnitTests;

namespace EatonvilleDanceStudio.Tests;

public class ClassControllerTests
{
    private static Mock<UserManager<ApplicationUser>> CreateMockUserManager(string? userId = null)
    {
        Mock<IUserStore<ApplicationUser>> store = new Mock<IUserStore<ApplicationUser>>();
        Mock<UserManager<ApplicationUser>> mgr = new Mock<UserManager<ApplicationUser>>(
            store.Object,
            null!, null!, null!, null!, null!, null!, null!, null!);

        mgr.Setup(m => m.GetUserId(It.IsAny<ClaimsPrincipal>()))
            .Returns(userId);

        return mgr;
    }

    private static ClaimsPrincipal CreatePrincipal(string? userId, params string[] roles)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }

        List<Claim> claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, userId)
        };

        foreach (string role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    private static ClassController CreateController(
        ApplicationDbContext context,
        Mock<UserManager<ApplicationUser>> userManagerMock,
        ClaimsPrincipal user)
    {
        return new ClassController(context, userManagerMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = user }
            }
        };
    }

    private static async Task SeedCatalogAsync(ApplicationDbContext context)
    {
        ApplicationUser instructor = new ApplicationUser
        {
            Id = "instructor-1",
            UserName = "miss.taylor@example.com",
            Email = "miss.taylor@example.com",
            FirstName = "Taylor",
            LastName = "Smith"
        };

        context.Users.Add(instructor);
        context.DanceClasses.AddRange(
            new DanceClass
            {
                Id = 1,
                ClassName = "Yoga",
                Description = "Relaxing evening flow.",
                MinimumAge = 16,
                MaximumAge = 99,
                RequiredSkillLevel = "All Levels",
                Capacity = 20,
                DayOfWeek = "Wednesday",
                StartTime = new TimeSpan(18, 30, 0),
                EndTime = new TimeSpan(19, 30, 0),
                MonthlyCost = 45.00m,
                InstructorId = instructor.Id,
                Instructor = instructor
            },
            new DanceClass
            {
                Id = 2,
                ClassName = "Ballet I",
                Description = "Foundational ballet technique.",
                MinimumAge = 6,
                MaximumAge = 9,
                RequiredSkillLevel = "Beginner",
                Capacity = 15,
                DayOfWeek = "Monday",
                StartTime = new TimeSpan(16, 0, 0),
                EndTime = new TimeSpan(17, 0, 0),
                MonthlyCost = 60.00m,
                InstructorId = instructor.Id,
                Instructor = instructor
            });

        await context.SaveChangesAsync();
    }

    private static DanceClass AddCompetitionClass(
        ApplicationDbContext context)
    {
        DanceClass competitionClass = new DanceClass
        {
            Id = 3,
            ClassName = "Competition Team Jazz",
            Description = "Competition team class.",
            MinimumAge = 8,
            MaximumAge = 18,
            RequiredSkillLevel = "Advanced",
            Capacity = 12,
            DayOfWeek = "Thursday",
            StartTime = new TimeSpan(17, 0, 0),
            EndTime = new TimeSpan(18, 0, 0),
            MonthlyCost = 90.00m
        };
        context.DanceClasses.Add(competitionClass);
        return competitionClass;
    }

    [Fact]
    public void ClassController_AuthorizationAttributes_AllowAnonymousCatalogAndProtectEnroll()
    {
        Type controllerType = typeof(ClassController);
        MethodInfo? indexMethod = controllerType.GetMethod(nameof(ClassController.Index));
        MethodInfo? detailsMethod = controllerType.GetMethod(nameof(ClassController.Details));
        MethodInfo? enrollMethod = controllerType.GetMethod(nameof(ClassController.Enroll));

        Assert.NotNull(controllerType.GetCustomAttribute<AuthorizeAttribute>());
        Assert.NotNull(indexMethod?.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(detailsMethod?.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(enrollMethod);
        Assert.Null(enrollMethod!.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public async Task Index_AnonymousVisitor_ReturnsFullCatalogOrderedByNameWithEmptyDancers()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);

        Mock<UserManager<ApplicationUser>> userMgr = CreateMockUserManager(null);
        ClassController controller = CreateController(context, userMgr, CreatePrincipal(null));

        IActionResult result = await controller.Index();

        ViewResult viewResult = Assert.IsType<ViewResult>(result);
        ClassBrowseViewModel model = Assert.IsType<ClassBrowseViewModel>(viewResult.Model);

        Assert.Equal(2, model.AvailableClasses.Count);
        Assert.Equal("Ballet I", model.AvailableClasses[0].ClassName);
        Assert.Equal("Yoga", model.AvailableClasses[1].ClassName);
        Assert.NotNull(model.AvailableClasses[1].Instructor);
        Assert.Empty(model.MyDancers);
        Assert.False(model.IsApprovedParent);
        userMgr.Verify(m => m.GetUserId(It.IsAny<ClaimsPrincipal>()), Times.Never);
    }

    [Fact]
    public async Task Index_VisitorSeesRecreationalClassesAndInviteOnlyPromotion()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);
        AddCompetitionClass(context);
        await context.SaveChangesAsync();

        ClassController controller = CreateController(
            context,
            CreateMockUserManager(null),
            CreatePrincipal(null));

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index());
        ClassBrowseViewModel model =
            Assert.IsType<ClassBrowseViewModel>(result.Model);

        Assert.Equal(2, model.RecreationalClasses.Count);
        Assert.Empty(model.CompetitionClasses);
        Assert.True(model.ShowCompetitionTeamPromotion);
    }

    [Fact]
    public async Task Index_ParentWithCompetitionTeamDancerSeesCompetitionSchedule()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);
        DanceClass competitionClass = AddCompetitionClass(context);
        const string parentUserId = "competition-parent-1";
        ApplicationUser parentUser = new ApplicationUser
        {
            Id = parentUserId,
            UserName = "team.parent@example.com",
            Email = "team.parent@example.com",
            FirstName = "Taylor",
            LastName = "Parent"
        };
        Dancer dancer = new Dancer
        {
            Id = 101,
            FirstName = "Lily",
            LastName = "Doe",
            DateOfBirth = new DateTime(2017, 5, 1),
            SkillLevel = "Advanced",
            ParentProfileId = 10
        };
        ParentProfile profile = new ParentProfile
        {
            Id = 10,
            UserId = parentUserId,
            User = parentUser,
            FirstName = "Taylor",
            LastName = "Parent",
            PrimaryPhone = "555-0100",
            EmergencyContactName = "John Doe",
            EmergencyContactPhone = "555-0101",
            AccountStatus = "Approved",
            Dancers = new List<Dancer> { dancer }
        };
        context.ParentProfiles.Add(profile);
        context.Enrollments.Add(new Enrollment
        {
            DancerId = dancer.Id,
            DanceClassId = competitionClass.Id,
            Status = "Enrolled"
        });
        await context.SaveChangesAsync();

        ClassController controller = CreateController(
            context,
            CreateMockUserManager(parentUserId),
            CreatePrincipal(parentUserId, "Parent"));

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index());
        ClassBrowseViewModel model =
            Assert.IsType<ClassBrowseViewModel>(result.Model);

        Assert.Equal(2, model.RecreationalClasses.Count);
        Assert.True(model.IsCompetitionTeamMember);
        Assert.Single(model.CompetitionClasses);
        Assert.Equal("Competition Team Jazz", model.CompetitionClasses[0].ClassName);
        Assert.IsType<ViewResult>(await controller.Details(competitionClass.Id));
    }

    [Fact]
    public async Task Index_ParentWithoutCompetitionTeamDancerSeesOnlyRecreationalClasses()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);
        AddCompetitionClass(context);
        const string parentUserId = "recreational-parent-1";
        ApplicationUser parentUser = new ApplicationUser
        {
            Id = parentUserId,
            UserName = "rec.parent@example.com",
            Email = "rec.parent@example.com",
            FirstName = "Jane",
            LastName = "Doe"
        };
        context.ParentProfiles.Add(new ParentProfile
        {
            Id = 10,
            UserId = parentUserId,
            User = parentUser,
            FirstName = "Jane",
            LastName = "Doe",
            PrimaryPhone = "555-0100",
            EmergencyContactName = "John Doe",
            EmergencyContactPhone = "555-0101",
            AccountStatus = "Approved",
            Dancers = new List<Dancer>
            {
                new Dancer
                {
                    Id = 101,
                    FirstName = "Lily",
                    LastName = "Doe",
                    DateOfBirth = new DateTime(2017, 5, 1),
                    SkillLevel = "Beginner",
                    ParentProfileId = 10
                }
            }
        });
        await context.SaveChangesAsync();

        ClassController controller = CreateController(
            context,
            CreateMockUserManager(parentUserId),
            CreatePrincipal(parentUserId, "Parent"));

        ViewResult result = Assert.IsType<ViewResult>(await controller.Index());
        ClassBrowseViewModel model =
            Assert.IsType<ClassBrowseViewModel>(result.Model);

        Assert.Equal(2, model.RecreationalClasses.Count);
        Assert.False(model.IsCompetitionTeamMember);
        Assert.Empty(model.CompetitionClasses);
        Assert.IsType<NotFoundResult>(await controller.Details(3));
    }

    [Fact]
    public async Task Index_ApprovedParent_PopulatesMyDancersAndSetsIsApprovedParent()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);

        const string parentUserId = "parent-approved-1";
        ApplicationUser parentUser = new ApplicationUser
        {
            Id = parentUserId,
            UserName = "jane@example.com",
            Email = "jane@example.com",
            FirstName = "Jane",
            LastName = "Doe"
        };
        ParentProfile profile = new ParentProfile
        {
            Id = 10,
            UserId = parentUserId,
            User = parentUser,
            FirstName = "Jane",
            LastName = "Doe",
            PrimaryPhone = "555-0100",
            EmergencyContactName = "John Doe",
            EmergencyContactPhone = "555-0101",
            AccountStatus = "Approved",
            Dancers = new List<Dancer>
            {
                new Dancer
                {
                    Id = 101,
                    FirstName = "Lily",
                    LastName = "Doe",
                    DateOfBirth = new DateTime(2017, 5, 1),
                    SkillLevel = "Beginner",
                    ParentProfileId = 10
                }
            }
        };
        context.ParentProfiles.Add(profile);
        await context.SaveChangesAsync();

        Mock<UserManager<ApplicationUser>> userMgr = CreateMockUserManager(parentUserId);
        ClassController controller = CreateController(context, userMgr, CreatePrincipal(parentUserId, "Parent"));

        IActionResult result = await controller.Index();

        ViewResult viewResult = Assert.IsType<ViewResult>(result);
        ClassBrowseViewModel model = Assert.IsType<ClassBrowseViewModel>(viewResult.Model);

        Assert.True(model.IsApprovedParent);
        Assert.Single(model.MyDancers);
        Assert.Equal("Lily", model.MyDancers[0].FirstName);
        Assert.Equal(2, model.AvailableClasses.Count);
    }

    [Fact]
    public async Task Index_PendingParent_ReturnsReadOnlyCatalogWithoutBlocking()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);

        const string parentUserId = "parent-pending-1";
        ApplicationUser pendingUser = new ApplicationUser
        {
            Id = parentUserId,
            UserName = "pat@example.com",
            Email = "pat@example.com",
            FirstName = "Pat",
            LastName = "Pending"
        };
        context.ParentProfiles.Add(new ParentProfile
        {
            Id = 11,
            UserId = parentUserId,
            User = pendingUser,
            FirstName = "Pat",
            LastName = "Pending",
            PrimaryPhone = "555-0102",
            EmergencyContactName = "Chris Pending",
            EmergencyContactPhone = "555-0103",
            AccountStatus = "Pending"
        });
        await context.SaveChangesAsync();

        Mock<UserManager<ApplicationUser>> userMgr = CreateMockUserManager(parentUserId);
        ClassController controller = CreateController(context, userMgr, CreatePrincipal(parentUserId, "Parent"));

        IActionResult result = await controller.Index();

        ViewResult viewResult = Assert.IsType<ViewResult>(result);
        ClassBrowseViewModel model = Assert.IsType<ClassBrowseViewModel>(viewResult.Model);

        Assert.False(model.IsApprovedParent);
        Assert.Empty(model.MyDancers);
        Assert.Equal(2, model.AvailableClasses.Count);
    }

    [Theory]
    [InlineData("Director")]
    [InlineData("Instructor")]
    [InlineData("Dancer")]
    public async Task Index_StaffOrDancer_ReturnsCatalogWithoutParentLookup(string role)
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);

        Mock<UserManager<ApplicationUser>> userMgr = CreateMockUserManager("staff-1");
        ClassController controller = CreateController(context, userMgr, CreatePrincipal("staff-1", role));

        IActionResult result = await controller.Index();

        ViewResult viewResult = Assert.IsType<ViewResult>(result);
        ClassBrowseViewModel model = Assert.IsType<ClassBrowseViewModel>(viewResult.Model);

        Assert.False(model.IsApprovedParent);
        Assert.Empty(model.MyDancers);
        Assert.Equal(2, model.AvailableClasses.Count);
        userMgr.Verify(m => m.GetUserId(It.IsAny<ClaimsPrincipal>()), Times.Never);
    }

    [Fact]
    public async Task Details_AnonymousVisitorWithValidId_ReturnsClassAndInstructor()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);

        Mock<UserManager<ApplicationUser>> userMgr = CreateMockUserManager(null);
        ClassController controller = CreateController(context, userMgr, CreatePrincipal(null));

        IActionResult result = await controller.Details(1);

        ViewResult viewResult = Assert.IsType<ViewResult>(result);
        ClassDetailsViewModel model = Assert.IsType<ClassDetailsViewModel>(viewResult.Model);

        Assert.Equal("Yoga", model.DanceClass.ClassName);
        Assert.NotNull(model.DanceClass.Instructor);
        Assert.Equal("Taylor", model.DanceClass.Instructor!.FirstName);
        Assert.Empty(model.MyDancers);
        Assert.False(model.IsApprovedParent);
    }

    [Fact]
    public async Task Details_AnonymousVisitorCannotViewCompetitionTeamClass()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);
        AddCompetitionClass(context);
        await context.SaveChangesAsync();

        ClassController controller = CreateController(
            context,
            CreateMockUserManager(null),
            CreatePrincipal(null));

        IActionResult result = await controller.Details(3);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_InvalidId_ReturnsNotFound()
    {
        using ApplicationDbContext context = TestDbContextFactory.Create();
        await SeedCatalogAsync(context);

        Mock<UserManager<ApplicationUser>> userMgr = CreateMockUserManager(null);
        ClassController controller = CreateController(context, userMgr, CreatePrincipal(null));

        IActionResult result = await controller.Details(999);

        Assert.IsType<NotFoundResult>(result);
    }
}