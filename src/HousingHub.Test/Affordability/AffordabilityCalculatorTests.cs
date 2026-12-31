using HousingHub.Model.Enums;
using HousingHub.Model.Rules;
using Xunit;

namespace HousingHub.Test.Affordability;

/// <summary>
/// The grading rule an owner reads a candidate through.
/// </summary>
/// <remarks>
/// Worth testing closely because the band is the only thing we say about somebody's
/// money, and an owner will treat it as fact. Rent figures here are annual, in kobo,
/// as they are everywhere in this codebase.
/// </remarks>
public class AffordabilityCalculatorTests
{
    private const long Rent = 350_000_00L;

    [Fact]
    public void NoIncomeOnFile_IsUnverified_NotAFailure()
    {
        // Somebody who has not been asked is not somebody who failed. Grading them
        // Stretched would punish them for our own silence.
        Assert.Equal(AffordabilityBand.Unverified, AffordabilityCalculator.Grade(Rent, null));
        Assert.Equal(AffordabilityBand.Unverified, AffordabilityCalculator.Grade(Rent, 0));
    }

    [Fact]
    public void APropertyWithNoPrice_CannotBeGraded()
    {
        Assert.Equal(AffordabilityBand.Unverified, AffordabilityCalculator.Grade(0, 5_000_000_00L));
    }

    [Theory]
    // Rent is 10% of income — far inside the 40% default.
    [InlineData(3_500_000_00L, AffordabilityBand.Comfortable)]
    // 35%: under the threshold but over three quarters of it.
    [InlineData(1_000_000_00L, AffordabilityBand.Adequate)]
    // 70%: over.
    [InlineData(500_000_00L, AffordabilityBand.Stretched)]
    public void GradesAgainstTheDefaultThreshold(long income, AffordabilityBand expected)
    {
        Assert.Equal(expected, AffordabilityCalculator.Grade(Rent, income));
    }

    [Fact]
    public void ExactlyOnTheThreshold_IsAdequate_NotStretched()
    {
        // Rent is exactly 40% of income. The owner said 40% was acceptable, so the
        // person who meets it exactly has met it.
        Assert.Equal(AffordabilityBand.Adequate, AffordabilityCalculator.Grade(Rent, 875_000_00L));
    }

    [Fact]
    public void ExactlyThreeQuartersOfTheThreshold_IsStillComfortable()
    {
        // 30% against a 40% threshold: the boundary of the headroom rule.
        Assert.Equal(AffordabilityBand.Comfortable, AffordabilityCalculator.Grade(Rent, 1_166_666_67L));
    }

    [Fact]
    public void TheOwnersThresholdChangesTheAnswer()
    {
        // The same person and the same rent, graded by two owners. 50% of income:
        // over a strict owner's line and inside a relaxed one's. This is the point of
        // letting owners set it rather than imposing one platform-wide rule.
        const long income = 700_000_00L;

        Assert.Equal(AffordabilityBand.Stretched, AffordabilityCalculator.Grade(Rent, income, 40));
        Assert.Equal(AffordabilityBand.Adequate, AffordabilityCalculator.Grade(Rent, income, 55));
    }

    [Theory]
    [InlineData(0, AffordabilityCalculator.MinThresholdPercent)]
    [InlineData(5, AffordabilityCalculator.MinThresholdPercent)]
    [InlineData(95, AffordabilityCalculator.MaxThresholdPercent)]
    [InlineData(35, 35)]
    public void AnOwnersThresholdIsHeldInsideTheMeaningfulRange(int given, int expected)
    {
        // A 5% threshold would grade nearly everyone Stretched and a 95% one would
        // grade nearly everyone Comfortable. Either way the band stops carrying
        // information, which is worse than not showing it.
        Assert.Equal(expected, AffordabilityCalculator.Clamp(given));
    }

    [Fact]
    public void AnAbsurdThreshold_DoesNotEscapeTheClampWhenGrading()
    {
        // Rent is 70% of income. An owner storing 200% must not turn that Comfortable.
        Assert.Equal(
            AffordabilityBand.Stretched,
            AffordabilityCalculator.Grade(Rent, 500_000_00L, thresholdPercent: 200));
    }
}
