namespace HousingHub.Core.CustomResponses;

public static class ResponseMessages
{
    public const string Successful = "Success.";
    public const string Failed = "Something went wrong. Please try again.";

    /// <summary>
    /// Client-facing message for an unhandled exception.
    /// </summary>
    /// <remarks>
    /// Services previously returned ex.Message directly, which leaks internals —
    /// table names, driver errors, stack-adjacent detail — to any caller who can
    /// trigger a failure. The full exception is still logged server-side.
    /// </remarks>
    public const string UnexpectedError = "Something went wrong on our end. Please try again.";
    public const string CustomerAlreadyExists = "Customer with the same email or phone number already exists.";

    // Auth messages
    public const string InvalidCredentials = "Invalid email or password.";
    public const string LoginSuccess = "Login successful.";
    public const string EmailAlreadyVerified = "Email is already verified.";
    public const string EmailNotVerified = "Please verify your email before logging in.";
    public const string EmailVerificationSuccess = "Email verified successfully.";
    /// <summary>
    /// Covers a wrong link, an expired one and an already-used one alike.
    /// </summary>
    /// <remarks>
    /// One message for all three on purpose — telling somebody which it was tells
    /// anybody who asks which addresses are registered. The action is the same in
    /// every case, so the sentence names the action.
    /// </remarks>
    public const string EmailVerificationFailed = "That link has expired or has already been used. Sign in and we'll send you a new one.";
    /// <summary>
    /// Says the same thing whether the address is registered, not registered, or
    /// asked a moment ago — the three cases this endpoint must not distinguish.
    /// </summary>
    /// <remarks>
    /// The second sentence earns its place: a second request inside the cooldown
    /// sends no new email, so somebody waiting for one needs to know the link they
    /// already have is the one to use.
    /// </remarks>
    public const string PasswordResetTokenSent = "If that email is registered, we've sent a link to it. If you asked a moment ago, use the link we already sent — it's still the right one.";
    public const string PasswordResetSuccess = "Password reset successfully.";
    /// <summary>
    /// The commonest cause is an older email: asking for a second link retires the
    /// first, so the newest message in the inbox is the one that works.
    /// </summary>
    public const string PasswordResetFailed = "This link has expired, has already been used, or has been replaced by a newer one. Check for a more recent email, or ask for a new link.";
    public const string PasswordChangeSuccess = "Password changed successfully.";
    public const string CurrentPasswordIncorrect = "Current password is incorrect.";
    public const string GoogleSignInFailed = "We couldn't sign you in with Google. Please try again.";
    public const string InvalidRefreshToken = "Your session has ended. Please sign in again.";
    public const string OtpSent = "If that email is registered, a login code has been sent.";
    public const string OtpInvalidOrExpired = "That code is wrong or has expired. Check it again, or ask for a new one.";
    public const string OtpTooManyAttempts = "Too many incorrect attempts. Please request a new code.";
    public const string AccountUsesGoogleAuth = "This account uses Google sign-in. Please use Google to log in.";
    public const string AccountUsesLocalAuth = "This account uses email/password sign-in. Please log in with your password.";

    // Account linking
    public const string AccountHasNoPassword = "This account was created with Google. Sign in with Google, or use \"Forgot password\" to set a password.";
    public const string GoogleEmailNotVerified = "Google hasn't verified this email address, so we can't link it to an existing Housing Hub account.";
    public const string GoogleAccountMismatch = "This email is already linked to a different Google account.";
    public const string AccountTypeAlreadySet = "Your account type has already been set.";

    public static string ResendVerificationTooSoon(int secondsRemaining)
    {
        var minutes = secondsRemaining / 60;
        var seconds = secondsRemaining % 60;
        var wait = minutes > 0 ? $"{minutes}m {seconds:D2}s" : $"{seconds}s";
        return $"A verification link was just sent. Please wait {wait} before requesting another.";
    }

    public const string InvalidAccountType = "Choose a valid account type.";
    public const string NoFileProvided = "No file was provided. Please attach a document and try again.";

    // Property messages
    public const string UnauthorizedPropertyAction = "Only home owners or agents can manage properties.";
    public const string PropertyNotOwnedByUser = "You do not have permission to modify this property.";
    public const string InvalidFileType = "Only image and video files are allowed.";
    public const string OwnerNotManagedByHousingHub = "This owner isn't managed by HousingHub, so an admin can't post a listing on their behalf.";

    /// <summary>
    /// Shown when an owner tries to publish before their identity has been verified.
    /// Deliberately explains the state and the way out of it — this is a legitimate
    /// user doing the right thing slightly early, not an attacker.
    /// </summary>
    public const string KycRequiredToPublish = "Your identity is still being verified. You can keep editing this listing, and you'll be able to publish it as soon as verification is complete.";

    /// <summary>Shown when the owner hasn't submitted identity documents at all yet.</summary>
    public const string KycNotSubmitted = "Please complete identity verification before publishing a listing. You can keep editing it in the meantime.";

    // ── Verification pipeline ────────────────────────────────────

    public const string VerificationCaseNotFound = "We couldn't find that verification request.";
    public const string VerificationCaseNotEditable = "This verification request has already been submitted, so its documents can't be changed. Contact support if something needs correcting.";
    public const string VerificationCaseAlreadySubmitted = "This verification request has already been submitted.";
    public const string VerificationCaseNotAwaitingReview = "This verification request isn't awaiting a decision.";
    public const string VerificationPaymentRequired = "This verification request hasn't been paid for yet. Complete the payment and it will go straight to our review team.";

    // ── Payments ─────────────────────────────────────────────────
    //
    // None of these name the provider or describe our configuration. A payer who
    // cannot pay needs to know what to do next, not which environment variable is
    // missing — that goes to the log.

    public const string PaymentsNotEnabled = "Payments aren't switched on yet.";
    public const string PaymentsNotConfigured = "We can't take payments at the moment. Please try again shortly, or contact support if it persists.";
    public const string PaymentCouldNotStart = "We couldn't start that payment. Please try again.";
    public const string PaymentAlreadySettled = "This has already been paid for.";
    public const string PaymentCaseNotPayable = "This verification request isn't awaiting payment.";

    // ── Tenancies ────────────────────────────────────────────────

    public const string TenancyCandidateNotInspected = "You can only choose someone who has completed an inspection for this property.";
    public const string TenancyAlreadyLive = "You've already chosen someone for this property. Withdraw that first if you want to pick somebody else.";
    public const string TenancyPriceNotSet = "Set a price on this listing before choosing a tenant — it's what the agreement and the payment are based on.";
    public const string TenancyNotCancellable = "This can no longer be cancelled from here.";
    public const string TenancyCandidateSelected = "Chosen. We've let them know, and the listing is now marked under offer.";
    public const string TenancyWithdrawn = "Withdrawn. The listing is available again and we've told them.";
    public const string TenancyDeclined = "You've let them know you're not going ahead.";

    // ── Tenancy documents ────────────────────────────────────────

    public const string TenancyNotComposing = "This request has already been sent. You can't change what's being asked for.";
    public const string TenancyAgreementRequired = "Add the tenancy agreement before sending — every let needs one.";
    public const string TenancyOneAgreementOnly = "There can only be one tenancy agreement in a request.";
    public const string TenancySignDocumentMissingFile = "Upload the document you want them to sign.";

    public const string TenancySignDocumentUnsupportedType = "A document to be signed in the app has to be a PDF or a photo. Use 'print, sign and upload' for anything else.";
    public const string TenancyUploadDocumentHasFile = "You don't attach a file to a document you're asking them to provide.";
    public const string TenancyNoDocumentsRequested = "Add at least the tenancy agreement before sending.";
    public const string TenancyDocumentNotYours = "We couldn't find that document.";
    public const string TenancyDocumentNotAwaitingYou = "That document isn't waiting on you.";
    public const string TenancyDocumentNotAwaitingReview = "That document isn't waiting for a decision.";
    public const string TenancyRejectionReasonRequired = "Give a reason. It's the only thing telling them what to change.";
    public const string TenancyCannotESignThisLease = "A lease of this kind can't be signed electronically in Nigeria. Ask them to download it, sign it and send it back.";
    public const string TenancyDocumentsSent = "Sent. They've been emailed and can start straight away.";
    public const string TenancyDocumentSubmitted = "Sent to the owner for review.";
    public const string TenancyDocumentAccepted = "Accepted.";
    public const string TenancyDocumentRejected = "Sent back with your reason.";
    public const string TenancyAllDocumentsAccepted = "Everything's agreed. The next step is payment.";

    // Refunds. Shown to staff rather than customers, so these can name the actual
    // obstacle — an admin who is told "something went wrong" cannot act on it.
    public const string RefundReasonRequired = "Give a reason of at least ten characters. It is recorded against the refund and is what explains the money leaving months from now.";
    public const string RefundAlreadyInProgress = "This payment has already been refunded, or a refund is already in flight.";
    public const string RefundNotPossible = "Only a payment the provider has confirmed can be refunded.";
    public const string RefundNotConfirmedByProvider = "The payment provider does not report this as a successful charge, so there is nothing to send back. Check it in the provider's dashboard first.";
    public const string VerificationDecisionNoteRequired = "A reason is required so the applicant knows what to do next.";
    public const string VerificationDocumentsNotAllReviewed = "Every document must be reviewed before the case can be approved.";
    public const string VerificationDocumentRejectionReasonRequired = "A reason is required when rejecting a document.";
    public const string VerificationCaseCancelled = "That verification request has been cancelled.";
    public const string VerificationCaseNotCancellable = "This request has already been submitted, so it can't be cancelled. Contact support if you need it withdrawn.";

    public const string VerificationSubjectRequired = "A property must be specified for a title verification request.";
    public const string VerificationPropertyNotOwned = "You can only request verification for your own listing.";

    public static string VerificationDocumentsMissing(IEnumerable<string> documentNames) =>
        $"Please attach the following before submitting: {string.Join(", ", documentNames)}.";

    // Inspection messages
    public const string InspectionNotPending = "Only pending inspections can be accepted or declined.";
    public const string InspectionNotPendingOrRescheduled = "Only pending or rescheduled inspections can be responded to.";
    public const string InspectionNotOwner = "Only the property owner can respond to inspections.";
    public const string InspectionNotCustomer = "Only the customer who scheduled the inspection can respond to a reschedule.";
    /// <summary>Shown when someone tries to answer a reschedule they proposed.</summary>
    public const string InspectionAwaitingOtherParty = "You proposed this new time. It's waiting on the other person to accept or decline.";

    public const string InspectionNotParticipant = "Only the property owner or the customer who scheduled the inspection can reschedule.";
    public const string InspectionCannotReschedule = "Only pending or confirmed inspections can be rescheduled.";
    public const string CannotInspectOwnProperty = "You cannot schedule an inspection for your own property.";
    public const string InspectionAlreadyPending = "You already have a pending inspection request for this property.";
    public const string InspectionAlreadyHandedOff = "This inspection has already been handed off to HousingHub.";
    public const string InspectionCannotHandOff = "Completed, declined, or cancelled inspections can't be handed off.";
    public const string InspectionNotHandedOff = "This inspection hasn't been handed off to HousingHub yet, so it can't be assigned to staff.";
    public const string CannotReportOwnProperty = "You cannot report your own property.";
    public const string PropertyReportSubmitted = "Thanks — your report has been submitted for review.";


    // ── Chat ─────────────────────────────────────────────────────

    public const string ChatCannotMessageSelf = "You cannot send a message to yourself.";
    public const string ChatNotParticipant = "You are not a participant in this conversation.";

    /// <summary>
    /// The "sender" is the caller's own account, so naming it as a sender is
    /// meaningless to them — they did not know they were one. An admin messaging
    /// from the dashboard hits this path too, hence "your account" rather than
    /// anything role-specific.
    /// </summary>
    public const string ChatSenderNotFound = "We couldn't find your account. Please sign in again.";

    public const string ChatRecipientNotFound = "We couldn't find the person you're trying to message.";

    // ── Notifications ────────────────────────────────────────────

    public const string NotificationNotOwned = "You can only mark your own notifications as read.";

    // ── KYC documents ────────────────────────────────────────────

    public const string KycDocumentNotOnFile = "No identity document has been uploaded for this account.";
    public const string KycDocumentUploaded = "Document uploaded successfully.";
    public const string KycSubmitted = "Your documents have been submitted. We'll let you know once verification is complete.";
    public const string InvalidCustomerId = "That customer reference isn't valid.";

    /// <summary>
    /// Shown beside a freshly minted presigned URL. The ten minutes is the
    /// expiry in <c>IFileStorageService</c>; if that changes, this changes.
    /// </summary>
    public const string PresignedLinkValidity = "Link valid for 10 minutes.";

    // ── Customer administration ──────────────────────────────────

    public const string CustomerSuspended = "Customer suspended.";
    public const string CustomerReactivated = "Customer reactivated.";

    // ── Property administration ──────────────────────────────────

    public const string DuplicateFlagDismissed = "Duplicate flag dismissed.";

    // ── Admin accounts ───────────────────────────────────────────

    public const string AdminProfileUpdated = "Profile updated.";
    public const string AdminPasswordIncorrectOrNotFound = "Current password is incorrect, or that admin no longer exists.";
    public const string StaffMemberCreated = "Staff member created.";
    public const string StaffAccountDeactivated = "Staff account deactivated.";
    public const string StaffAccountReactivated = "Staff account reactivated.";
    public const string CannotDeactivateOwnAccount = "You cannot deactivate your own account.";
    public const string AdminPromotedToSuperAdmin = "Admin promoted to SuperAdmin.";

    // ── Inspections (continued) ──────────────────────────────────

    public const string InspectionCannotCancel = "Completed or already cancelled inspections can't be cancelled.";

    /// <summary>Worker summary. Pluralised properly rather than emitting "reminder(s)".</summary>
    // ── Payout accounts ──────────────────────────────────────────

    public const string TenancyCandidateNotIdentityVerified = "This person hasn't confirmed their identity yet. We've asked them to, and you'll be able to choose them once they have.";

    public const string VerificationIncomeRequired = "Record the annual income you established from the documents before approving this one. The figure is the whole point of the check.";

    public const string PayoutAccountSaved = "Saved. Rent for your properties will be paid into this account.";

    /// <summary>
    /// Names what is wrong and what to do, without saying whose account it is.
    /// </summary>
    /// <remarks>
    /// The resolved name is deliberately absent. Somebody probing account numbers
    /// would otherwise get a name lookup out of a refusal, which is a directory of
    /// account holders built one guess at a time.
    /// </remarks>
    public const string PayoutAccountNameMismatch = "That account isn't in your name. Rent can only be paid into an account belonging to the verified account holder — use one of your own, or update your name with us if it has changed.";

    /// <summary>
    /// The bank answered without a name on it.
    /// </summary>
    /// <remarks>
    /// Its own message rather than the generic one, because "something went wrong
    /// on our end" sent somebody hunting a server fault when the answer was that
    /// the provider had returned a shape we were not reading.
    /// </remarks>
    public const string PayoutAccountNameUnavailable = "The bank didn't give us a name for that account. Check the number and the bank, then try again.";

    public const string PayoutAccountNeedsIdentity = "Verify your identity before adding a payout account. We check that the account belongs to you, and we can't do that until we know who you are.";

    public const string TenancyNotPayable = "This tenancy isn't ready to be paid for. Every document has to be accepted first.";

    public const string PayoutAccountRequired = "The owner hasn't set up an account to be paid into yet. We've let them know.";

    public const string InspectionCompleted = "Thanks — we've told the owner the viewing went ahead.";

    /// <summary>
    /// Names the three ways this can be refused rather than saying "can't do that",
    /// because the renter can act on two of them.
    /// </summary>
    public const string InspectionCannotComplete = "Only a confirmed viewing can be marked as done, and not before the day it's booked for. If this one was cancelled or has already closed, book another.";

    public const string InspectionCompleteNotCustomer = "Only the person who booked the viewing can say it happened.";

    public static string InspectionFollowUpsRun(int asked, int expired) =>
        $"Asked {asked} renter{(asked == 1 ? "" : "s")} whether their viewing happened; closed {expired} that were never answered.";

    public static string InspectionRemindersSent(int count) =>
        count == 1 ? "Sent 1 inspection reminder." : $"Sent {count} inspection reminders.";

    // ── Generic CRUD templates ───────────────────────────────────
    //
    // Roughly 160 call sites render their messages through these, which is why
    // they are worth getting right: they are the most-seen copy in the product.
    //
    // Every one of them used to emit an ungrammatical fragment -- "customer Not
    // Found", "Successfully created property file" -- built from a lowercase
    // entity noun and a Title-Cased verb. Call sites also disagreed on casing,
    // so "property" and "Property" produced two different messages for one
    // condition.
    //
    // The entity noun is normalised here rather than trusted to agree across
    // thirty-odd call sites, because it did not.

    /// <summary>Lowercases an entity noun for use mid-sentence.</summary>
    private static string Entity(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "record" : name.Trim().ToLowerInvariant();

    /// <summary>Sentence-initial form of an entity noun.</summary>
    private static string EntityCapitalised(string? name)
    {
        var entity = Entity(name);
        return char.ToUpperInvariant(entity[0]) + entity[1..];
    }

    public static string SetCreationSuccessMessage(string message) =>
        $"{EntityCapitalised(message)} created.";

    public static string SetUpdateSuccessMessage(string message) =>
        $"{EntityCapitalised(message)} updated.";

    public static string SetDeletedSuccessMessage(string message) =>
        $"{EntityCapitalised(message)} deleted.";

    public static string SetCreationFailureMessage(string message) =>
        $"We couldn't create that {Entity(message)}. Please try again.";

    public static string SetUpdateFailureMessage(string message) =>
        $"We couldn't update that {Entity(message)}. Please try again.";

    public static string SetDeletedFailureMessage(string message) =>
        $"We couldn't delete that {Entity(message)}. Please try again.";

    public static string SetNotFoundMessage(string message) =>
        $"We couldn't find that {Entity(message)}.";

    public static string SetAlreadyExistsMessage(string message) =>
        $"That {Entity(message)} already exists.";
} 
