using System.Collections.Generic;
using System.Linq;
using EatonvilleDanceStudio.Models;

namespace EatonvilleDanceStudio.Services;

public class TuitionCalculatorService : ITuitionCalculatorService
{
    public decimal CalculateMonthlyTuition(ParentProfile parent, List<Dancer> dancers)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(dancers);

        decimal grossTuition = 0m;
        int activeChildCount = 0;

        // Calculate gross tuition and count only dancers with active enrollments.
        foreach (Dancer dancer in dancers)
        {
            if (dancer == null || dancer.Enrollments == null)
            {
                continue;
            }

            bool hasActiveEnrollment = false;
            foreach (Enrollment enrollment in dancer.Enrollments)
            {
                if (enrollment == null
                    || !string.Equals(
                        enrollment.Status?.Trim(),
                        "Enrolled",
                        System.StringComparison.OrdinalIgnoreCase)
                    || enrollment.DanceClass == null)
                {
                    continue;
                }

                decimal monthlyCost = enrollment.DanceClass.MonthlyCost;
                if (monthlyCost < 0m)
                {
                    throw new System.ArgumentOutOfRangeException(
                        nameof(dancers),
                        "Class monthly costs cannot be negative.");
                }

                grossTuition += monthlyCost;
                hasActiveEnrollment = true;
            }

            if (hasActiveEnrollment)
            {
                activeChildCount++;
            }
        }

        if (grossTuition == 0m)
        {
            return 0m;
        }

        decimal childDiscountRate = 0m;

        if (activeChildCount == 2)
        {
            childDiscountRate = 0.10m;
        }
        else if (activeChildCount == 3)
        {
            childDiscountRate = 0.15m;
        }
        else if (activeChildCount == 4)
        {
            childDiscountRate = 0.20m;
        }
        else if (activeChildCount >= 5)
        {
            childDiscountRate = 0.25m;
        }

        decimal discountedTuition = grossTuition * (1m - childDiscountRate);

        if (parent.IsMilitaryOrFirstResponder)
        {
            discountedTuition *= 0.90m;
        }

        discountedTuition = decimal.Round(
            discountedTuition,
            2,
            System.MidpointRounding.AwayFromZero);

        return System.Math.Min(discountedTuition, 500.00m);
    }
}