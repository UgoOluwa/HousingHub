namespace HousingHub.Service.Commons.Email;

public interface IEmailService
{
    Task<bool> SendEmailVerificationAsync(string toEmail, string firstName, string verificationToken);
    Task<bool> SendPasswordResetAsync(string toEmail, string firstName, string resetToken);

    /// <summary>
    /// Sent when someone attempts to register with an address that already has an
    /// account. Registration returns the same response either way so it cannot be
    /// used to test whether an address is registered; this email is how the real
    /// account holder finds out, and how a legitimate user who forgot they had an
    /// account gets back in.
    /// </summary>
    Task<bool> SendRegistrationAttemptOnExistingAccountAsync(string toEmail, string firstName);
    /// <summary>Security notice sent after a password is successfully changed/reset.</summary>
    Task<bool> SendPasswordChangedAsync(string toEmail, string firstName);
    Task<bool> SendInspectionScheduledAsync(string ownerEmail, string ownerName, string customerName, string propertyTitle, DateTime scheduledDate, TimeSpan scheduledTime, string? note);
    /// <summary>Sent to the customer confirming their inspection request was submitted, pending the owner's response.</summary>
    Task<bool> SendInspectionBookingConfirmationAsync(string customerEmail, string customerName, string propertyTitle, DateTime scheduledDate, TimeSpan scheduledTime, string? note);
    Task<bool> SendInspectionResponseAsync(string customerEmail, string customerName, string ownerName, string propertyTitle, string action, string? note, DateTime? rescheduledDate, TimeSpan? rescheduledTime);
    /// <summary>Sent to a chat participant when they receive a new message while offline/unread.</summary>
    Task<bool> SendNewMessageAsync(string recipientEmail, string recipientName, string senderName, string messagePreview);
    /// <summary>Sent to both the owner and the customer ~24 hours before a confirmed inspection.</summary>
    Task<bool> SendInspectionReminderAsync(string recipientEmail, string recipientName, string otherPartyName, string propertyTitle, DateTime scheduledDate, TimeSpan scheduledTime);

    /// <summary>
    /// Asks the renter whether the viewing actually happened.
    /// </summary>
    /// <remarks>
    /// Sent once, after the slot has passed. Nothing downstream can move until
    /// somebody says the viewing took place, and the renter is the only party who
    /// both booked it and knows — so this is the question the whole rail waits on.
    /// </remarks>
    Task<bool> SendInspectionCompletionFollowUpAsync(
        string customerEmail, string customerName, string propertyTitle,
        DateTime scheduledDate, TimeSpan scheduledTime, Guid inspectionId, int daysUntilItCloses);

    /// <summary>
    /// Tells the owner the viewing is confirmed done, and what they can do next.
    /// </summary>
    /// <remarks>
    /// The owner has no reason to open the app at this point, and choosing a tenant
    /// is gated on exactly this — so the nudge goes to them rather than waiting for
    /// them to notice.
    /// </remarks>
    /// <summary>
    /// Tells an owner their tenant has paid and what is on its way to them.
    /// </summary>
    /// <remarks>
    /// Names what reached them rather than what the tenant was charged. Our service
    /// charge and the card fee were added on top and were never theirs, so the
    /// total would overstate what lands in their bank.
    /// </remarks>
    Task<bool> SendTenancyPaidToOwnerAsync(
        string ownerEmail, string ownerName, string tenantName, string propertyTitle,
        long receivedKobo, Guid tenancyId);

    Task<bool> SendInspectionCompletedToOwnerAsync(
        string ownerEmail, string ownerName, string customerName, string propertyTitle,
        Guid propertyId, string? comment);
    /// <summary>One-time login code for the admin dashboard's OTP-only sign-in.</summary>
    Task<bool> SendAdminOtpAsync(string toEmail, string firstName, string otpCode);
    Task<bool> SendKycApprovedAsync(string toEmail, string firstName);
    Task<bool> SendKycRejectedAsync(string toEmail, string firstName, string reason);

    /// <summary>
    /// Tells an applicant their business or property verification was approved.
    /// </summary>
    /// <param name="subjectDescription">"your agency" or the listing's title.</param>
    Task<bool> SendVerificationApprovedAsync(string toEmail, string firstName, string subjectDescription);

    /// <summary>
    /// Tells an applicant their verification was not approved, and why.
    /// </summary>
    /// <param name="reason">
    /// The reviewer's note, shown verbatim. Required by the service layer for exactly
    /// this reason: a rejection the applicant cannot act on becomes a support ticket.
    /// </param>
    Task<bool> SendVerificationRejectedAsync(string toEmail, string firstName, string subjectDescription, string reason);

    /// <summary>
    /// Tells someone their verification lapsed because a document expired.
    /// </summary>
    /// <remarks>
    /// Deliberately distinct from the rejection email. Nothing was wrong with the
    /// submission — it aged out — and somebody who reads this as a rejection goes
    /// looking for a mistake they did not make.
    /// </remarks>
    Task<bool> SendVerificationExpiredAsync(string toEmail, string firstName, string subjectDescription);

    /// <summary>
    /// Warns that a verification is about to lapse, while there is still time to act.
    /// </summary>
    /// <param name="daysRemaining">Days until it lapses. Shown, so it must be accurate.</param>
    /// <param name="expiresAt">The date itself, so the reader can diarise it.</param>
    Task<bool> SendVerificationExpiringSoonAsync(
        string toEmail, string firstName, string subjectDescription, int daysRemaining, DateTime expiresAt);
    Task<bool> SendAccountReactivatedAsync(string toEmail, string firstName);
    /// <summary>Sent to the property owner when an admin marks their listing verified.</summary>
    Task<bool> SendPropertyVerifiedAsync(string ownerEmail, string ownerName, string propertyTitle);
    /// <summary>Sent to the property owner when an admin unpublishes their listing.</summary>
    Task<bool> SendPropertyUnpublishedAsync(string ownerEmail, string ownerName, string propertyTitle, string reason);
    /// <summary>Sent to the property owner when an admin deletes their listing.</summary>
    Task<bool> SendPropertyDeletedAsync(string ownerEmail, string ownerName, string propertyTitle, string reason);
    /// <summary>Sent to each active SuperAdmin when a property owner hands an inspection off to HousingHub.</summary>
    Task<bool> SendInspectionHandoffToAdminsAsync(string adminEmail, string adminFirstName, string ownerName, string propertyTitle, DateTime scheduledDate, TimeSpan scheduledTime);
    /// <summary>Sent to a staff member when a SuperAdmin assigns them a handed-off inspection.</summary>
    Task<bool> SendStaffAssignedToInspectionAsync(string staffEmail, string staffFirstName, string propertyTitle, string ownerName, DateTime scheduledDate, TimeSpan scheduledTime);
    /// <summary>Sent to a customer when a newly published property matches one of their saved search preferences.</summary>
    Task<bool> SendPropertyAlertMatchAsync(string customerEmail, string customerFirstName, string propertyTitle, string propertyAddress, decimal price);

    /// <summary>
    /// A receipt, sent once a payment settles.
    /// </summary>
    /// <remarks>
    /// The only durable record the payer gets. Amounts are in kobo, as they are
    /// everywhere else, and converted for display inside the template — a receipt
    /// stating the wrong figure is worse than no receipt.
    /// </remarks>
    Task<bool> SendPaymentReceiptAsync(
        string toEmail,
        string firstName,
        string reference,
        string purposeDescription,
        long amountKobo,
        long identityFeeKobo,
        string? channel);

    /// <summary>
    /// Confirmation that money has been sent back.
    /// </summary>
    /// <remarks>
    /// Says how long a Nigerian card refund realistically takes to appear, because
    /// the alternative is a support conversation for every refund issued — the money
    /// leaves us immediately and reaches the payer's statement days later.
    /// </remarks>
    Task<bool> SendPaymentRefundedAsync(
        string toEmail,
        string firstName,
        string reference,
        long amountKobo,
        string reason);

    /// <summary>
    /// Tells somebody an owner has chosen them for a property.
    /// </summary>
    /// <remarks>
    /// Emailed as well as shown in-app because it is the one message in this product
    /// that changes where somebody is going to live. Carries the rent so the figure
    /// they were chosen at is on the record from the start.
    /// </remarks>
    /// <summary>
    /// Asks a chosen candidate to confirm their identity so the owner can proceed.
    /// </summary>
    /// <remarks>
    /// Goes to the candidate rather than the owner because they are the only person
    /// who can clear it. Names no document: what satisfies the check is the
    /// verification flow's business, and listing it here would go stale.
    /// </remarks>
    Task<bool> SendCandidateIdentityNeededAsync(
        string toEmail,
        string firstName,
        string propertyTitle);

    Task<bool> SendTenancyCandidateSelectedAsync(
        string toEmail,
        string firstName,
        string propertyTitle,
        long agreedRentKobo);

    /// <summary>
    /// Tells the tenant the owner has sent the paperwork.
    /// </summary>
    /// <remarks>
    /// Carries the total — rent plus every fee — because the whole point of showing
    /// fees before signing is that nobody meets a number for the first time at the
    /// payment step.
    /// </remarks>
    Task<bool> SendTenancyDocumentsRequestedAsync(
        string toEmail,
        string firstName,
        string propertyTitle,
        int documentCount,
        long totalKobo);
}
