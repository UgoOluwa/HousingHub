using HousingHub.Model.Enums;

namespace HousingHub.Model.Rules;

/// <summary>
/// Rent as a share of verified income, graded.
/// </summary>
/// <remarks>
/// <para>
/// The UK referencing model — Goodlord, HomeLet, Canopy — tests rent as a
/// proportion of gross income at 30–40%. The threshold is the owner's to set per
/// listing within limits, because a landlord relaxed about affordability should be
/// able to take a self-employed applicant a rigid formula would reject.
/// </para>
/// <para>
/// Annual against annual. Rent here is quoted for a year, which is how Nigerian
/// lets are written, so comparing it to a monthly figure would be wrong by twelve.
/// </para>
/// </remarks>
public static class AffordabilityCalculator
{
    /// <summary>What a landlord gets by default when they express no preference.</summary>
    public const int DefaultThresholdPercent = 40;

    /// <summary>
    /// Bounds on what an owner may set.
    /// </summary>
    /// <remarks>
    /// A ceiling as well as a floor. An owner demanding rent be under 5% of income
    /// has not set a prudent threshold, they have set one almost nobody in this
    /// market meets, and the band would stop carrying information.
    /// </remarks>
    public const int MinThresholdPercent = 10;
    public const int MaxThresholdPercent = 60;

    /// <summary>
    /// Grades one rent against one income.
    /// </summary>
    /// <param name="annualRentKobo">The rent being asked, for a year.</param>
    /// <param name="verifiedAnnualIncomeKobo">Null when nothing has been verified.</param>
    /// <param name="thresholdPercent">The owner's limit, or null for the default.</param>
    public static AffordabilityBand Grade(
        long annualRentKobo, long? verifiedAnnualIncomeKobo, int? thresholdPercent = null)
    {
        // Nothing on file is not a failing grade. It is somebody who has not been
        // asked, and showing it as a failure would punish them for our own silence.
        if (verifiedAnnualIncomeKobo is not { } income || income <= 0) return AffordabilityBand.Unverified;
        if (annualRentKobo <= 0) return AffordabilityBand.Unverified;

        var threshold = Clamp(thresholdPercent ?? DefaultThresholdPercent);
        var share = (decimal)annualRentKobo * 100m / income;

        if (share > threshold) return AffordabilityBand.Stretched;

        // "Comfortable" is reserved for real headroom rather than for scraping
        // under the line, because an owner reading it will take it to mean exactly
        // that. Three quarters of the threshold is the line.
        return share <= threshold * 0.75m ? AffordabilityBand.Comfortable : AffordabilityBand.Adequate;
    }

    /// <summary>Holds an owner's threshold inside the range where the band means something.</summary>
    public static int Clamp(int percent) =>
        Math.Clamp(percent, MinThresholdPercent, MaxThresholdPercent);
}
