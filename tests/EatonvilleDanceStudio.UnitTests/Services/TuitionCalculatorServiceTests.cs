using System;
using System.Collections.Generic;
using EatonvilleDanceStudio.Data;
using EatonvilleDanceStudio.Models;
using EatonvilleDanceStudio.Services;
using Xunit;

namespace EatonvilleDanceStudio.UnitTests.Services;

/// <summary>
/// Unit tests for monthly tuition calculation rules and discounts.
/// </summary>
public class TuitionCalculatorServiceTests
{
    // Builds a valid ParentProfile with all required fields populated.
    private static ParentProfile CreateParent(bool isServiceMember = false)
    {
        ApplicationUser user = new ApplicationUser
        {
            Id = "test-parent-user-id",
            UserName = "parent@example.com",
            Email = "parent@example.com",
            FirstName = "Test",
            LastName = "Parent"
        };

        return new ParentProfile
        {
            UserId = user.Id,
            User = user,
            FirstName = "Test",
            LastName = "Parent",
            PrimaryPhone = "253-555-0100",
            EmergencyContactName = "Emergency Contact",
            EmergencyContactPhone = "253-555-0199",
            AccountStatus = "Active",
            IsMilitaryOrFirstResponder = isServiceMember
        };
    }

    // Builds a dancer with required names and one enrollment.
    private static Dancer CreateDancerWithClass(
        decimal monthlyCost,
        string status = "Enrolled")
    {
        DanceClass danceClass = new DanceClass
        {
            ClassName = "Ballet Level 1",
            MonthlyCost = monthlyCost
        };

        Enrollment enrollment = new Enrollment
        {
            Status = status,
            DanceClass = danceClass
        };

        return new Dancer
        {
            FirstName = "Test",
            LastName = "Dancer",
            Enrollments = new List<Enrollment> { enrollment }
        };
    }

    [Fact]
    public void CalculateMonthlyTuition_ReturnsZero_WhenNoClassesEnrolled()
    {
        // Arrange: Set up service and a dancer with no classes.
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        List<Dancer> dancers = new List<Dancer>
        {
            new Dancer
            {
                FirstName = "Test",
                LastName = "Dancer",
                Enrollments = new List<Enrollment>()
            }
        };

        // Act: Calculate monthly tuition.
        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        // Assert: Tuition should be $0 when nothing is enrolled.
        Assert.Equal(0m, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_IgnoresNonEnrolledStatuses()
    {
        // Arrange: Include enrolled, waitlisted, and dropped classes.
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        Dancer dancer = new Dancer
        {
            FirstName = "Test",
            LastName = "Dancer",
            Enrollments = new List<Enrollment>
            {
                new Enrollment
                {
                    Status = "Enrolled",
                    DanceClass = new DanceClass
                    {
                        ClassName = "Tap",
                        MonthlyCost = 100m
                    }
                },
                new Enrollment
                {
                    Status = "Waitlisted",
                    DanceClass = new DanceClass
                    {
                        ClassName = "Jazz",
                        MonthlyCost = 75m
                    }
                },
                new Enrollment
                {
                    Status = "Dropped",
                    DanceClass = new DanceClass
                    {
                        ClassName = "Hip Hop",
                        MonthlyCost = 50m
                    }
                }
            }
        };
        List<Dancer> dancers = new List<Dancer> { dancer };

        // Act: Calculate tuition for the dancer.
        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        // Assert: Only the $100 enrolled class should count.
        Assert.Equal(100m, result);
    }

    [Theory]
    [InlineData(2, 100, 180.00)]
    [InlineData(3, 100, 255.00)]
    [InlineData(4, 100, 320.00)]
    [InlineData(5, 100, 375.00)]
    public void CalculateMonthlyTuition_AppliesMultiChildDiscounts(
        int childCount,
        decimal costPerChild,
        decimal expectedTuition)
    {
        // Arrange: Create one enrolled class per child.
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        List<Dancer> dancers = new List<Dancer>();

        for (int index = 0; index < childCount; index++)
        {
            dancers.Add(CreateDancerWithClass(costPerChild));
        }

        // Act: Calculate tuition across multiple children.
        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        // Assert: Multi-child discount tiers match expected amounts.
        Assert.Equal(expectedTuition, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_AppliesMilitaryDiscount()
    {
        // Arrange: Two $100 classes => $180 after 10%, then $162 after 10%.
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent(isServiceMember: true);
        List<Dancer> dancers = new List<Dancer>
        {
            CreateDancerWithClass(100m),
            CreateDancerWithClass(100m)
        };

        // Act: Calculate tuition with service discount active.
        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        // Assert: Final tuition is $162.00.
        Assert.Equal(162.00m, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_CapsTotalAtFiveHundredDollars()
    {
        // Arrange: One dancer with a $650 class above the cap.
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        List<Dancer> dancers = new List<Dancer>
        {
            CreateDancerWithClass(650m)
        };

        // Act: Calculate monthly tuition.
        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        // Assert: Result is capped at $500.00.
        Assert.Equal(500.00m, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_DiscountsOnlyDancersWithEnrolledClasses()
    {
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        List<Dancer> dancers = new List<Dancer>
        {
            CreateDancerWithClass(100m),
            new Dancer
            {
                FirstName = "Inactive",
                LastName = "Dancer",
                Enrollments = new List<Enrollment>()
            },
            CreateDancerWithClass(75m, "Waitlisted")
        };

        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        Assert.Equal(100m, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_RecognizesEnrolledStatusCaseInsensitively()
    {
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        List<Dancer> dancers = new List<Dancer>
        {
            CreateDancerWithClass(100m, "enrolled")
        };

        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        Assert.Equal(100m, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_RejectsNegativeClassPrice()
    {
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent();
        List<Dancer> dancers = new List<Dancer>
        {
            CreateDancerWithClass(-25m)
        };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => service.CalculateMonthlyTuition(parent, dancers));
    }

    [Fact]
    public void CalculateMonthlyTuition_RoundsDiscountedTuitionToCents()
    {
        TuitionCalculatorService service = new TuitionCalculatorService();
        ParentProfile parent = CreateParent(isServiceMember: true);
        List<Dancer> dancers = new List<Dancer>
        {
            CreateDancerWithClass(10.01m)
        };

        decimal result = service.CalculateMonthlyTuition(parent, dancers);

        Assert.Equal(9.01m, result);
    }

    [Fact]
    public void CalculateMonthlyTuition_RejectsNullParent()
    {
        TuitionCalculatorService service = new TuitionCalculatorService();

        Assert.Throws<ArgumentNullException>(
            () => service.CalculateMonthlyTuition(null!, new List<Dancer>()));
    }
}