using System.ComponentModel;

namespace HousingHub.Model.Enums;

/// <summary>
/// How comfortably a renter's verified income covers a particular rent.
/// </summary>
/// <remarks>
/// <para>
/// A band rather than a number, and the only thing an owner is shown. The renter's
/// income, their payslips and their bank statements stay with us — handing those
/// over invites judgements a landlord is not qualified to make and exposes the
/// platform to discrimination claims. See docs/transaction-lifecycle-plan.md.
/// </para>
/// <para>
/// <b>Nothing here blocks anybody.</b> A large share of Nigerian renters are
/// informally employed and thinly banked, and a formula tuned to salaried
/// applicants declines people who can genuinely pay. The band informs the owner's
/// decision; the owner makes it.
/// </para>
/// <para>Persisted on no row today, but numbered as though it were.</para>
/// </remarks>
public enum AffordabilityBand
{
    /// <summary>
    /// No verified income on file.
    /// </summary>
    /// <remarks>
    /// Not a failure and must never be shown as one. It is the ordinary state of
    /// somebody who has not been asked yet.
    /// </remarks>
    [Description("Not checked")]
    Unverified = 0,

    /// <summary>Rent is at or under the owner's threshold, with room to spare.</summary>
    [Description("Comfortable")]
    Comfortable = 1,

    /// <summary>Rent is near the owner's threshold.</summary>
    [Description("Adequate")]
    Adequate = 2,

    /// <summary>
    /// Rent is above the owner's threshold.
    /// </summary>
    /// <remarks>
    /// Stretched, not rejected. A guarantor, savings or family support are
    /// ordinary here and none of them appear in a ratio.
    /// </remarks>
    [Description("Stretched")]
    Stretched = 3,
}
