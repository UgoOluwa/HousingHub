using System.Text.Json;
using HousingHub.Core.CustomResponses;
using HousingHub.Data.RepositoryInterfaces.Common;
using HousingHub.Model.Entities;
using HousingHub.Model.Enums;
using HousingHub.Service.Commons.Email;
using HousingHub.Service.Commons.Payments;
using HousingHub.Service.Dtos.Payment;
using HousingHub.Service.PaymentService.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HousingHub.Service.PaymentService;

/// <summary>
/// Collecting fees owed to Housing Hub.
/// </summary>
/// <remarks>
/// <para>
/// Three rules hold everywhere in here, and each of them is a class of bug that
/// payment integrations reliably ship with:
/// </para>
/// <list type="number">
/// <item>
/// <b>A client never supplies an amount.</b> Every figure is computed from the fee
/// catalogue at the moment the attempt is created, and re-checked against the
/// gateway before anything is handed over.
/// </item>
/// <item>
/// <b>A redirect is not evidence.</b> The payer controls the browser that returns
/// to the callback URL, so arriving there proves nothing. Only a signed webhook,
/// re-read from the gateway, settles a payment.
/// </item>
/// <item>
/// <b>Everything is idempotent.</b> Webhooks are retried by design. The state
/// machine on <see cref="Payment"/> makes a repeat delivery a no-op rather than a
/// second entitlement.
/// </item>
/// </list>
/// <para>
/// It deliberately does not depend on <c>IVerificationService</c>. Submitting a
/// case stays that service's single responsibility, and this one only answers
/// whether a subject has been paid for — which keeps the dependency one-way and
/// means there is exactly one code path that moves a case out of Draft.
/// </para>
/// </remarks>
public class PaymentService : IPaymentService
{
    /// <summary>
    /// How long an unfinished attempt is offered back before a new one is started.
    /// </summary>
    /// <remarks>
    /// Exists to stop a refreshed page becoming a second charge. Short enough that a
    /// payer who genuinely abandoned one and came back later gets a fresh attempt
    /// rather than a stale gateway page.
    /// </remarks>
    private static readonly TimeSpan PendingAttemptReuseWindow = TimeSpan.FromMinutes(15);

    private const string ReferenceIndex = "Reference-index";
    private const string SubjectIndex = "SubjectId-index";
    private const string CustomerIndex = "CustomerId-index";

    private readonly IUnitOfWOrk _unitOfWork;
    private readonly IPaymentGateway _gateway;
    private readonly ICallbackUrlResolver _callbacks;
    private readonly PaymentFeeCatalogue _fees;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentService> _logger;

    public PaymentService(
        IUnitOfWOrk unitOfWork,
        IPaymentGateway gateway,
        ICallbackUrlResolver callbacks,
        PaymentFeeCatalogue fees,
        IEmailService emailService,
        IConfiguration configuration,
        ILogger<PaymentService> logger)
    {
        _unitOfWork = unitOfWork;
        _gateway = gateway;
        _callbacks = callbacks;
        _fees = fees;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    public bool IsPaymentRequired => _fees.IsEnabled;

    public async Task<BaseResponse<PaymentQuoteDto>> QuoteVerificationCaseAsync(Guid customerId, Guid caseId)
    {
        try
        {
            var (verificationCase, customer, error) = await LoadOwnedCaseAsync(customerId, caseId);
            if (verificationCase is null || customer is null) return Fail<PaymentQuoteDto>(error!);

            // Ownership is still checked before answering, even when nothing is
            // charged — the reply says whether this case needs paying for, which is
            // not a question a stranger should be able to ask about it.
            if (!_fees.IsEnabled)
            {
                return Ok(new PaymentQuoteDto(
                    PaymentPurpose.IdentityVerification, 0, 0, 0, _fees.Currency,
                    IncludesIdentityVerification: false,
                    IsAlreadyPaid: false,
                    IsPaymentRequired: false));
            }

            if (!TryPrice(verificationCase.SubjectType, customer, out var pricing, out var priceError))
                return Fail<PaymentQuoteDto>(priceError!);

            var alreadyPaid = await HasSettledPaymentAsync(caseId);

            return Ok(new PaymentQuoteDto(
                pricing.Purpose,
                pricing.PurposeFeeKobo,
                pricing.IdentityFeeKobo,
                pricing.PurposeFeeKobo + pricing.IdentityFeeKobo,
                _fees.Currency,
                pricing.IdentityFeeKobo > 0,
                alreadyPaid,
                IsPaymentRequired: true));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error quoting verification case {CaseId}", caseId);
            return Fail<PaymentQuoteDto>(ResponseMessages.UnexpectedError);
        }
    }

    public async Task<BaseResponse<PaymentDto>> InitialiseVerificationPaymentAsync(
        Guid customerId, Guid caseId, string? callbackUrl)
    {
        try
        {
            if (!_fees.IsEnabled)
                return Fail<PaymentDto>(ResponseMessages.PaymentsNotEnabled);

            var (verificationCase, customer, error) = await LoadOwnedCaseAsync(customerId, caseId);
            if (verificationCase is null || customer is null) return Fail<PaymentDto>(error!);

            // Only a draft is payable. A case already with review has been paid for,
            // and a decided one cannot be paid for again.
            if (verificationCase.Status != VerificationCaseStatus.Draft)
                return Fail<PaymentDto>(ResponseMessages.PaymentCaseNotPayable);

            if (await HasSettledPaymentAsync(caseId))
                return Fail<PaymentDto>(ResponseMessages.PaymentAlreadySettled);

            if (!TryPrice(verificationCase.SubjectType, customer, out var pricing, out var priceError))
                return Fail<PaymentDto>(priceError!);

            // Hand back an attempt already in flight rather than registering another.
            var reusable = await FindReusablePendingAttemptAsync(caseId, pricing);
            if (reusable is not null)
                return Ok(PaymentDto.From(reusable));

            var payment = new Payment(
                reference: $"HH-{Guid.NewGuid():N}",
                customerId: customerId,
                purpose: pricing.Purpose,
                subjectId: caseId,
                purposeFeeKobo: pricing.PurposeFeeKobo,
                identityFeeKobo: pricing.IdentityFeeKobo,
                currency: _fees.Currency,
                provider: _gateway.Name);

            // Persisted before the gateway is called, not after. A webhook can arrive
            // while the initialise response is still in flight, and it needs a row to
            // land on — otherwise a real payment is confirmed against a reference this
            // system has never heard of.
            if (!await _unitOfWork.PaymentCommands.InsertAsync(payment))
                return Fail<PaymentDto>(ResponseMessages.UnexpectedError);

            var initialisation = await _gateway.InitialiseAsync(new GatewayChargeRequest(
                Reference: payment.Reference,
                AmountKobo: payment.AmountKobo,
                CustomerEmail: customer.Email,
                Currency: payment.Currency,
                CallbackUrl: _callbacks.Resolve(callbackUrl),
                Metadata: new Dictionary<string, string>
                {
                    ["purpose"] = pricing.Purpose.ToString(),
                    ["verificationCaseId"] = caseId.ToString(),
                    ["customerId"] = customerId.ToString(),
                }));

            if (!initialisation.IsSuccessful || string.IsNullOrWhiteSpace(initialisation.AuthorisationUrl))
            {
                payment.TryFail(PaymentStatus.Failed, initialisation.Error);
                await _unitOfWork.PaymentCommands.UpdateAsync(payment);
                await _unitOfWork.SaveAsync();
                return Fail<PaymentDto>(initialisation.Error ?? ResponseMessages.PaymentCouldNotStart);
            }

            payment.RecordInitialisation(initialisation.AuthorisationUrl, initialisation.ProviderReference);
            await _unitOfWork.PaymentCommands.UpdateAsync(payment);
            await _unitOfWork.SaveAsync();

            return Ok(PaymentDto.From(payment));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initialising payment for verification case {CaseId}", caseId);
            return Fail<PaymentDto>(ResponseMessages.UnexpectedError);
        }
    }

    public async Task<bool> IsSubjectPaidForAsync(Guid subjectId)
    {
        // Not "no payment found, so no". With charging switched off there is nothing
        // to find and nothing to pay, and every caller gating on this should proceed.
        if (!_fees.IsEnabled) return true;

        return await HasSettledPaymentAsync(subjectId);
    }

    public async Task<BaseResponse<PaymentDto>> GetByReferenceAsync(Guid customerId, string reference)
    {
        try
        {
            var payment = await FindByReferenceAsync(reference);

            // Same answer for "no such payment" and "somebody else's payment". A
            // distinguishable response would turn this into an oracle for guessing
            // references.
            if (payment is null || payment.CustomerId != customerId)
                return Fail<PaymentDto>(ResponseMessages.SetNotFoundMessage("payment"));

            return Ok(PaymentDto.From(payment));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading payment {Reference}", reference);
            return Fail<PaymentDto>(ResponseMessages.UnexpectedError);
        }
    }

    public async Task<BaseResponse<PaymentDto>> ReconcileAsync(Guid customerId, string reference)
    {
        try
        {
            var payment = await FindByReferenceAsync(reference);

            // Same answer for "no such payment" and "somebody else's payment", as
            // everywhere else a reference is accepted from a client.
            if (payment is null || payment.CustomerId != customerId)
                return Fail<PaymentDto>(ResponseMessages.SetNotFoundMessage("payment"));

            // Only a payment still waiting has anything to learn from the provider.
            // Re-asking about a settled one would spend a call to be told what we
            // already acted on, and a refunded one would be reported as paid.
            if (payment.Status == PaymentStatus.Pending)
            {
                await SettleFromGatewayAsync(payment, CancellationToken.None);

                // Re-read: settling writes through the repository, and the instance
                // above is not necessarily the one that was updated.
                payment = await FindByReferenceAsync(reference) ?? payment;
            }

            return Ok(PaymentDto.From(payment));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reconciling payment {Reference}", reference);
            return Fail<PaymentDto>(ResponseMessages.UnexpectedError);
        }
    }

    public async Task<BaseResponse<List<PaymentDto>>> GetMyPaymentsAsync(Guid customerId)
    {
        try
        {
            var payments = await _unitOfWork.PaymentQueries.QueryByIndexAsync(CustomerIndex, customerId);

            var dtos = payments
                .OrderByDescending(p => p.DateCreated)
                .Select(PaymentDto.From)
                .ToList();

            return Ok(dtos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing payments for customer {CustomerId}", customerId);
            return new BaseResponse<List<PaymentDto>>(
                new List<PaymentDto>(), false, string.Empty, ResponseMessages.UnexpectedError);
        }
    }

    /// <inheritdoc />
    public async Task<bool> HandleWebhookAsync(
        string rawBody, string? signatureHeader, CancellationToken cancellationToken = default)
    {
        // Authenticity first, before the body is parsed, let alone acted on. An
        // unsigned or wrongly signed body is discarded without being read.
        if (!_gateway.IsWebhookAuthentic(rawBody, signatureHeader))
        {
            _logger.LogWarning("Rejected a payment webhook with a missing or invalid signature");
            return false;
        }

        string? eventName;
        string? reference;

        try
        {
            using var document = JsonDocument.Parse(rawBody);
            var root = document.RootElement;

            eventName = root.TryGetProperty("event", out var e) ? e.GetString() : null;

            reference = null;
            if (root.TryGetProperty("data", out var data))
            {
                // Charge events carry `reference`; refund events carry
                // `transaction_reference` and use `reference` for the refund's own
                // identifier. Reading the wrong one on a refund would look up a
                // payment that does not exist and silently drop the event.
                if (data.TryGetProperty("transaction_reference", out var tr))
                    reference = tr.GetString();

                if (string.IsNullOrWhiteSpace(reference) && data.TryGetProperty("reference", out var r))
                    reference = r.GetString();
            }
        }
        catch (JsonException ex)
        {
            // Signed but unparseable. Retrying will not change the outcome, so accept
            // it and stop the provider redelivering forever.
            _logger.LogError(ex, "A signed payment webhook could not be parsed");
            return true;
        }

        var handled = eventName?.ToLowerInvariant();

        if (handled is not ("charge.success" or "refund.processed" or "refund.failed"))
        {
            _logger.LogInformation("Ignoring payment webhook event {Event}", eventName);
            return true;
        }

        if (string.IsNullOrWhiteSpace(reference))
        {
            _logger.LogError("A {Event} webhook arrived with no reference", eventName);
            return true;
        }

        var payment = await FindByReferenceAsync(reference);
        if (payment is null)
        {
            // Almost always a webhook for another environment pointed at this one —
            // dev and production share a Paystack account until they have separate
            // ones. Accepted so it is not redelivered indefinitely.
            _logger.LogWarning("Payment webhook for unknown reference {Reference}", reference);
            return true;
        }

        if (handled is "refund.processed" or "refund.failed")
            return await HandleRefundEventAsync(payment, handled, rawBody);

        return await SettleFromGatewayAsync(payment, cancellationToken);
    }

    /// <summary>
    /// Asks the provider what happened, and acts on the answer.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Shared by the webhook and by the reconcile a payer's own return triggers,
    /// so the two can never settle a payment under different rules. Both routes
    /// land on <c>TrySettle</c>, which only ever moves a payment out of Pending —
    /// so whichever arrives second changes nothing.
    /// </para>
    /// <para>
    /// Returns false only when the provider could not be reached, which is the
    /// webhook's signal to ask for redelivery.
    /// </para>
    /// </remarks>
    private async Task<bool> SettleFromGatewayAsync(Payment payment, CancellationToken cancellationToken)
    {
        var reference = payment.Reference;

        // Re-read from the gateway rather than trusting the amount in the payload.
        // The signature proves the body came from the provider; asking the provider
        // directly is what proves it is still true and was not a replay of an
        // earlier, smaller charge.
        var transaction = await _gateway.GetTransactionAsync(reference, cancellationToken);
        if (transaction is null)
        {
            _logger.LogError("Could not verify {Reference} with the gateway; asking for redelivery", reference);
            return false;
        }

        if (transaction.Status != GatewayTransactionStatus.Successful)
        {
            if (payment.TryFail(
                    transaction.Status == GatewayTransactionStatus.Abandoned
                        ? PaymentStatus.Abandoned
                        : PaymentStatus.Failed,
                    transaction.FailureReason))
            {
                await _unitOfWork.PaymentCommands.UpdateAsync(payment);
                await _unitOfWork.SaveAsync();
            }

            return true;
        }

        var outcome = payment.TrySettle(
            transaction.AmountKobo, transaction.ProviderReference, transaction.Channel);

        switch (outcome)
        {
            case PaymentSettlementOutcome.Settled:
                await _unitOfWork.PaymentCommands.UpdateAsync(payment);
                await _unitOfWork.SaveAsync();
                _logger.LogInformation(
                    "Settled payment {Reference} for {AmountKobo} kobo, purpose {Purpose}, subject {SubjectId}",
                    payment.Reference, payment.AmountKobo, payment.Purpose, payment.SubjectId);

                // The thing the payment was for. Before the receipt, because the
                // receipt is a courtesy and this is the entitlement — a tenant who
                // has paid should not be able to read their receipt while the
                // tenancy still says it is waiting for money.
                await FulfilAsync(payment);

                // After the save, and never in front of it. The payment is the
                // record; the receipt is a courtesy. A failing mail provider must
                // not cost somebody the thing they have paid for, and SendAsync
                // swallows its own failures precisely so this cannot throw here.
                await SendReceiptAsync(payment);
                return true;

            case PaymentSettlementOutcome.AlreadySettled:
                // Expected, not exceptional: providers retry.
                return true;

            case PaymentSettlementOutcome.AmountMismatch:
                await _unitOfWork.PaymentCommands.UpdateAsync(payment);
                await _unitOfWork.SaveAsync();
                _logger.LogError(
                    "Payment {Reference} confirmed for {PaidKobo} kobo against an expected {ExpectedKobo}. Flagged; nothing handed over.",
                    payment.Reference, transaction.AmountKobo, payment.AmountKobo);
                return true;

            default:
                _logger.LogWarning(
                    "Payment {Reference} could not be settled from status {Status}", payment.Reference, payment.Status);
                return true;
        }
    }

    /// <summary>
    /// Records the outcome of a refund the provider has told us about.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The signed payload is taken at its word here, unlike a charge, and the reason
    /// is that the risk runs the other way. Accepting a forged <i>charge</i> would
    /// hand over a paid service; accepting a forged <i>refund</i> would tell somebody
    /// their money is coming back when it is not. The signature check is what stops
    /// both, and there is no entitlement being granted to re-verify against.
    /// </para>
    /// <para>
    /// Handles a refund issued directly in the provider's dashboard too — that
    /// arrives as a webhook having never passed through this application, which is
    /// why <c>TryCompleteRefund</c> accepts a payment that was merely Successful.
    /// </para>
    /// </remarks>
    private async Task<bool> HandleRefundEventAsync(Payment payment, string eventName, string rawBody)
    {
        long? amountKobo = null;
        string? refundReference = null;

        try
        {
            using var document = JsonDocument.Parse(rawBody);
            if (document.RootElement.TryGetProperty("data", out var data))
            {
                if (data.TryGetProperty("amount", out var amount) && amount.TryGetInt64(out var value))
                    amountKobo = value;

                // The refund's own identifier, distinct from the charge's.
                if (data.TryGetProperty("id", out var id))
                    refundReference = id.ToString();
            }
        }
        catch (JsonException)
        {
            // Already parsed once to get here, so this is close to impossible — but
            // a missing amount is survivable: the figure we asked for stands.
            _logger.LogWarning("Could not read refund detail from {Event} for {Reference}", eventName, payment.Reference);
        }

        if (eventName == "refund.failed")
        {
            long owedKobo = payment.RefundAmountKobo ?? payment.AmountKobo;

            // Flags rather than quietly restoring. This arrives long after the admin
            // stopped watching, and it means we told somebody their money was coming
            // back and it did not — so it goes into the queue a person actually
            // reads, not only into the log.
            if (payment.TryFlagFailedRefund("The payment provider could not complete the refund."))
            {
                await _unitOfWork.PaymentCommands.UpdateAsync(payment);
                await _unitOfWork.SaveAsync();

                // And still logged at error level, which is what reaches Sentry.
                // The queue tells whoever handles money; this tells whoever handles
                // the system. They are not the same person and both need to know.
                _logger.LogError(
                    "Refund FAILED for payment {Reference} ({AmountKobo} kobo). The payer is still owed this money and it has been flagged for review.",
                    payment.Reference, owedKobo);
            }

            return true;
        }

        var outcome = payment.TryCompleteRefund(amountKobo, refundReference);

        if (outcome == RefundOutcome.Completed)
        {
            await _unitOfWork.PaymentCommands.UpdateAsync(payment);
            await _unitOfWork.SaveAsync();
            _logger.LogInformation(
                "Refund completed for payment {Reference}, {AmountKobo} kobo",
                payment.Reference, payment.RefundAmountKobo);

            await SendRefundEmailAsync(payment);
        }

        // AlreadyInProgress on a repeat delivery, which is expected. Either way the
        // provider has been answered and should not redeliver.
        return true;
    }

    private async Task SendReceiptAsync(Payment payment)
    {
        var customer = await _unitOfWork.CustomerQueries.GetByIdAsync(payment.CustomerId);
        if (customer is null || string.IsNullOrWhiteSpace(customer.Email))
        {
            _logger.LogWarning(
                "Settled payment {Reference} but could not find an address to send a receipt to", payment.Reference);
            return;
        }

        await _emailService.SendPaymentReceiptAsync(
            customer.Email,
            customer.FirstName,
            payment.Reference,
            DescribePurpose(payment.Purpose),
            payment.AmountKobo,
            payment.IdentityFeeKobo,
            payment.Channel);
    }

    private async Task SendRefundEmailAsync(Payment payment)
    {
        var customer = await _unitOfWork.CustomerQueries.GetByIdAsync(payment.CustomerId);
        if (customer is null || string.IsNullOrWhiteSpace(customer.Email))
        {
            _logger.LogWarning(
                "Refunded payment {Reference} but could not find an address to tell the payer", payment.Reference);
            return;
        }

        await _emailService.SendPaymentRefundedAsync(
            customer.Email,
            customer.FirstName,
            payment.Reference,
            payment.RefundAmountKobo ?? payment.AmountKobo,
            // A refund always has a reason by the time it completes — TryBeginRefund
            // requires one. The fallback covers a refund issued in the provider's
            // dashboard, which reaches us with no reason of ours attached.
            payment.RefundReason ?? "Refunded by Housing Hub");
    }

    /// <summary>Wording for a receipt. Never the enum name.</summary>
    internal static string DescribePurpose(PaymentPurpose purpose) => purpose switch
    {
        PaymentPurpose.BusinessVerification => "Business verification",
        PaymentPurpose.PropertyVerification => "Property title verification",
        PaymentPurpose.IdentityVerification => "Identity verification",
        _ => "Verification",
    };

    // ── internals ────────────────────────────────────────────────

    private sealed record Pricing(PaymentPurpose Purpose, long PurposeFeeKobo, long IdentityFeeKobo);

    /// <summary>
    /// Prices a case, bundling the identity fee when the payer does not already hold
    /// identity verification.
    /// </summary>
    /// <remarks>
    /// One rule on both sides of the marketplace: identity is bundled into the first
    /// paid verification you need, and never charged again. An agent pays for it with
    /// their business verification, an owner with their first property verification,
    /// and whoever gets there second pays only for the thing itself.
    /// </remarks>
    private bool TryPrice(
        VerificationSubjectType subjectType,
        Customer customer,
        out Pricing pricing,
        out string? error)
    {
        pricing = new Pricing(PaymentPurpose.IdentityVerification, 0, 0);

        var purpose = subjectType switch
        {
            VerificationSubjectType.Business => PaymentPurpose.BusinessVerification,
            VerificationSubjectType.Property => PaymentPurpose.PropertyVerification,
            VerificationSubjectType.Identity => PaymentPurpose.IdentityVerification,
            VerificationSubjectType.Financial => PaymentPurpose.AffordabilityCheck,
            _ => (PaymentPurpose?)null,
        };

        if (purpose is null)
        {
            error = ResponseMessages.UnexpectedError;
            return false;
        }

        if (!_fees.TryGetFeeKobo(purpose.Value, out var purposeFee, out var feeError))
        {
            // The configuration problem goes to the log; the payer gets something
            // true that does not describe our deployment.
            _logger.LogError("Cannot price {Purpose}: {Error}", purpose, feeError);
            error = ResponseMessages.PaymentsNotConfigured;
            return false;
        }

        long identityFee = 0;

        // Not bundled onto itself, and not charged to somebody who already holds it.
        if (purpose != PaymentPurpose.IdentityVerification && !customer.IsKycVerified)
        {
            if (!_fees.TryGetFeeKobo(PaymentPurpose.IdentityVerification, out identityFee, out var identityError))
            {
                _logger.LogError("Cannot price the bundled identity check: {Error}", identityError);
                error = ResponseMessages.PaymentsNotConfigured;
                return false;
            }
        }

        pricing = new Pricing(purpose.Value, purposeFee, identityFee);
        error = null;
        return true;
    }

    /// <summary>
    /// Hands over whatever the payment was for.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Only a tenancy has anything to hand over here. A verification payment is
    /// read back by the verification service when the case is submitted, so there
    /// is nothing for this to do — the entitlement is a question that gets asked,
    /// not a flag that gets set.
    /// </para>
    /// <para>
    /// Swallows its own failures. The money has arrived and the payment is already
    /// recorded as settled; throwing here would turn a successful payment into a
    /// failed webhook that the provider then retries, and the retry would find the
    /// payment already settled and do nothing at all.
    /// </para>
    /// </remarks>
    private async Task FulfilAsync(Payment payment)
    {
        if (payment.Purpose != PaymentPurpose.TenancyRent || payment.SubjectId is not { } tenancyId) return;

        try
        {
            var tenancy = await _unitOfWork.TenancyQueries.GetByIdAsync(tenancyId);

            if (tenancy is null)
            {
                // Paid for something that is not there. Loud, because somebody is
                // out of pocket and no amount of retrying will fix it.
                _logger.LogError(
                    "Payment {Reference} settled against tenancy {TenancyId}, which does not exist",
                    payment.Reference, tenancyId);
                return;
            }

            if (!tenancy.TryActivate())
            {
                // Expected on a replay — an already-active tenancy stays active.
                _logger.LogInformation(
                    "Tenancy {TenancyId} was not activated by {Reference}; it is {Status}",
                    tenancyId, payment.Reference, tenancy.Status);
                return;
            }

            await _unitOfWork.TenancyCommands.UpdateAsync(tenancy);
            await _unitOfWork.SaveAsync();

            _logger.LogInformation(
                "Tenancy {TenancyId} is active: {Reference} settled for {AmountKobo} kobo",
                tenancyId, payment.Reference, payment.AmountKobo);

            await NotifyOwnerPaidAsync(tenancy, payment);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not activate tenancy {TenancyId} after payment {Reference}",
                tenancyId, payment.Reference);
        }
    }

    /// <summary>
    /// Tells the owner their tenant has paid.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The end of the rail, and the only event in it the owner has no reason to be
    /// watching for — everything before this they set in motion themselves. Without
    /// it the tenancy goes active in silence and they find out by happening to open
    /// the app.
    /// </para>
    /// <para>
    /// Reports what reached them, not what the tenant was charged. Our service
    /// charge and the card fee were added on top and were never theirs, so the
    /// total would overstate what lands in their bank by exactly the part we kept.
    /// </para>
    /// <para>
    /// Swallows its own failures, like every other notification on a settlement
    /// path. The money has arrived and the tenancy is already active; a mail
    /// provider having a bad minute must not undo that.
    /// </para>
    /// </remarks>
    private async Task NotifyOwnerPaidAsync(Tenancy tenancy, Payment payment)
    {
        try
        {
            var property = await _unitOfWork.PropertyQueries.GetByIdAsync(tenancy.PropertyId);
            var owner = await _unitOfWork.CustomerQueries.GetByIdAsync(tenancy.LandlordCustomerId);
            var tenant = await _unitOfWork.CustomerQueries.GetByIdAsync(tenancy.TenantCustomerId);

            if (owner is null) return;

            var propertyTitle = property?.Title ?? "your property";
            var tenantName = tenant is null
                ? "Your tenant"
                : $"{tenant.FirstName} {tenant.LastName}".Trim();

            // Falls back to the whole charge when nothing was split off. A payment
            // with no recorded platform share was all theirs.
            var received = payment.SettledToOthersKobo > 0
                ? payment.SettledToOthersKobo
                : payment.AmountKobo;

            var notification = Notification.ForTenancy(
                tenancy.LandlordCustomerId,
                tenancy.Id,
                NotificationType.TenancyPaid,
                "You have been paid",
                $"{tenantName} has paid for \"{propertyTitle}\". {received / 100:N0} naira is on its way to your account — the rent and your fees in full.");

            await _unitOfWork.NotificationCommands.InsertAsync(notification);
            await _unitOfWork.SaveAsync();

            if (!string.IsNullOrWhiteSpace(owner.Email))
            {
                await _emailService.SendTenancyPaidToOwnerAsync(
                    owner.Email, owner.FirstName, tenantName, propertyTitle, received, tenancy.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not tell owner {OwnerId} they were paid", tenancy.LandlordCustomerId);
        }
    }

    private async Task<(VerificationCase? Case, Customer? Customer, string? Error)> LoadOwnedCaseAsync(
        Guid customerId, Guid caseId)
    {
        var verificationCase = await _unitOfWork.VerificationCaseQueries.GetByIdAsync(caseId);

        // Ownership is re-checked here rather than trusted from the caller, and the
        // not-found and not-yours answers are the same one.
        if (verificationCase is null || verificationCase.SubmittedByCustomerId != customerId)
            return (null, null, ResponseMessages.SetNotFoundMessage("verification request"));

        var customer = await _unitOfWork.CustomerQueries.GetByIdAsync(customerId);
        if (customer is null)
            return (null, null, ResponseMessages.SetNotFoundMessage("customer"));

        return (verificationCase, customer, null);
    }

    private async Task<Payment?> FindByReferenceAsync(string reference)
    {
        var matches = await _unitOfWork.PaymentQueries.QueryByIndexAsync(ReferenceIndex, reference);
        return matches.FirstOrDefault();
    }

    private async Task<bool> HasSettledPaymentAsync(Guid subjectId)
    {
        var payments = await _unitOfWork.PaymentQueries.QueryByIndexAsync(SubjectIndex, subjectId);
        return payments.Any(p => p.Status == PaymentStatus.Successful);
    }

    /// <summary>
    /// A pending attempt for the same subject, at the same price, still inside the
    /// reuse window and with somewhere to send the payer.
    /// </summary>
    /// <remarks>
    /// The price is part of the match on purpose. If the fee changed since the
    /// attempt was created, the stale attempt would charge the old amount and then
    /// fail the amount check on settlement — so a repriced case starts fresh.
    /// </remarks>
    private async Task<Payment?> FindReusablePendingAttemptAsync(Guid subjectId, Pricing pricing)
    {
        var payments = await _unitOfWork.PaymentQueries.QueryByIndexAsync(SubjectIndex, subjectId);
        var cutoff = DateTime.UtcNow - PendingAttemptReuseWindow;
        var expectedTotal = pricing.PurposeFeeKobo + pricing.IdentityFeeKobo;

        return payments
            .Where(p => p.Status == PaymentStatus.Pending)
            .Where(p => p.AmountKobo == expectedTotal)
            .Where(p => !string.IsNullOrWhiteSpace(p.AuthorisationUrl))
            .Where(p => p.DateCreated >= cutoff)
            .OrderByDescending(p => p.DateCreated)
            .FirstOrDefault();
    }

    private static BaseResponse<T> Ok<T>(T data) =>
        new(data, true, string.Empty, ResponseMessages.Successful);

    private static BaseResponse<T> Fail<T>(string message) =>
        new(default, false, string.Empty, message);
}
