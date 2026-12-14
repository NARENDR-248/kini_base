using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    public class ReasonDto { public string Reason { get; set; } = string.Empty; }
    public class VerifyPaymentRequestDto { public bool BankTransactionConfirmed { get; set; } }
    public class PlanChoiceDto { public int PlanId { get; set; } public string BillingCycle { get; set; } = "Monthly"; }
    public class AssignSubscriptionDto { public int OrganizationId { get; set; } public int PlanId { get; set; } public string BillingCycle { get; set; } = "Monthly"; }
    public class ExtendTrialDto { public int Days { get; set; } }
    public class RenewDto { public string BillingCycle { get; set; } = "Monthly"; }

    /// <summary>Upload form for proof of payment (multipart).</summary>
    public class PaymentProofForm
    {
        public string? Utr { get; set; }
        public decimal Amount { get; set; }
        public DateTime? PaidOn { get; set; }
        public IFormFile? Screenshot { get; set; }

        public PaymentProofInput ToInput() => new() { Utr = Utr, Amount = Amount, PaidOn = PaidOn, Screenshot = Screenshot };
    }

    public class PublicCheckoutDto : OrganizationApplicationDto
    {
        public int PlanId { get; set; }
        public string BillingCycle { get; set; } = "Monthly";
        /// <summary>Website template the owner picked (Phase 6B). Checked against the plan on the server.</summary>
        public string? WebsiteTemplate { get; set; }
    }

    internal static class BillingResults
    {
        public static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (BillingException ex)
            {
                return new ObjectResult(new { success = false, code = ex.Code, message = ex.Message, errors = ex.Errors }) { StatusCode = ex.StatusCode };
            }
            catch (OrganizationLifecycleException ex)
            {
                return new ObjectResult(new { success = false, code = ex.Code, message = ex.Message, errors = ex.Errors }) { StatusCode = ex.StatusCode };
            }
        }

        public static BillingCycle Cycle(string? value, bool allowTrial = false)
        {
            if (Enum.TryParse<BillingCycle>(value?.Trim(), true, out var cycle) && (allowTrial || cycle != BillingCycle.Trial))
                return cycle;
            throw BillingException.Invalid("billingCycle", allowTrial ? "Choose Monthly, Annual or Trial." : "Choose Monthly or Annual.");
        }

        public static int SuperAdminId(ClaimsPrincipal user) => int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    }

    // =====================================================================
    // Super Admin
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/plans")]
    public class SuperAdminPlansController : ControllerBase
    {
        private readonly ISubscriptionPlanService _plans;
        public SuperAdminPlansController(ISubscriptionPlanService plans) => _plans = plans;
        private int Me => BillingResults.SuperAdminId(User);

        [PlatformPermission(PlatformPermissionCodes.PlansView)]
        [HttpGet]
        public Task<IActionResult> List([FromQuery] bool includeArchived = false, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _plans.ListAsync(includeArchived, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansView)]
        [HttpGet("suggested")]
        public Task<IActionResult> Suggested(CancellationToken ct) => BillingResults.Run(async () => Ok(await _plans.SuggestedDefaultsAsync(ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansView)]
        [HttpGet("{id:int}")]
        public Task<IActionResult> Get(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _plans.GetAsync(id, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansManage)]
        [HttpPost]
        public Task<IActionResult> Create([FromBody] SubscriptionPlanInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(StatusCodes.Status201Created, await _plans.CreateAsync(dto, Me, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansManage)]
        [HttpPut("{id:int}")]
        public Task<IActionResult> Update(int id, [FromBody] SubscriptionPlanInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _plans.UpdateAsync(id, dto, Me, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansManage)]
        [HttpPost("{id:int}/activate")]
        public Task<IActionResult> Activate(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _plans.SetStatusAsync(id, SubscriptionPlanStatus.Active, Me, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansManage)]
        [HttpPost("{id:int}/deactivate")]
        public Task<IActionResult> Deactivate(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _plans.SetStatusAsync(id, SubscriptionPlanStatus.Inactive, Me, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansManage)]
        [HttpPost("{id:int}/archive")]
        public Task<IActionResult> Archive(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _plans.SetStatusAsync(id, SubscriptionPlanStatus.Archived, Me, ct)));

        [PlatformPermission(PlatformPermissionCodes.PlansManage)]
        [HttpPost("{id:int}/duplicate")]
        public Task<IActionResult> Duplicate(int id, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(StatusCodes.Status201Created, await _plans.DuplicateAsync(id, Me, ct)));
    }

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/subscriptions")]
    public class SuperAdminSubscriptionsController : ControllerBase
    {
        private readonly SubscriptionBillingService _billing;
        public SuperAdminSubscriptionsController(SubscriptionBillingService billing) => _billing = billing;
        private int Me => BillingResults.SuperAdminId(User);

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsView)]
        [HttpGet]
        public Task<IActionResult> List([FromQuery] SubscriptionListQuery query, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _billing.ListSubscriptionsAsync(query, ct)));

        /// <summary>Assign: creates a checkout the organization pays, or starts a trial right away.</summary>
        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost]
        public Task<IActionResult> Assign([FromBody] AssignSubscriptionDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(StatusCodes.Status201Created,
                OrderDto.From(await _billing.AssignAsync(dto.OrganizationId, dto.PlanId, BillingResults.Cycle(dto.BillingCycle, allowTrial: true), Me, ct))));

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsView)]
        [HttpGet("{id:int}")]
        public Task<IActionResult> Get(int id, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var item = await _billing.GetSubscriptionAsync(id, ct);
            return Ok(new { subscription = item, details = await _billing.GetOrganizationSubscriptionAsync(item.OrganizationId, ct) });
        });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsView)]
        [HttpGet("{id:int}/history")]
        public Task<IActionResult> History(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _billing.HistoryAsync(id, ct)));

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsView)]
        [HttpGet("by-organization/{organizationId:int}")]
        public Task<IActionResult> ByOrganization(int organizationId, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _billing.GetOrganizationSubscriptionAsync(organizationId, ct)));

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/renew")]
        public Task<IActionResult> Renew(int id, [FromBody] RenewDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var s = await _billing.GetSubscriptionAsync(id, ct);
            return Ok(OrderDto.From(await _billing.RenewAsync(s.OrganizationId, BillingResults.Cycle(dto.BillingCycle), BillingActor.SuperAdmin(Me), ct)));
        });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/upgrade")]
        public Task<IActionResult> Upgrade(int id, [FromBody] PlanChoiceDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var s = await _billing.GetSubscriptionAsync(id, ct);
            return Ok(OrderDto.From(await _billing.CreateOrderAsync(s.OrganizationId, dto.PlanId, BillingResults.Cycle(dto.BillingCycle), BillingActor.SuperAdmin(Me), ct)));
        });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/downgrade")]
        public Task<IActionResult> Downgrade(int id, [FromBody] PlanChoiceDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var s = await _billing.GetSubscriptionAsync(id, ct);
            return Ok(await _billing.ScheduleDowngradeAsync(s.OrganizationId, dto.PlanId, BillingActor.SuperAdmin(Me), ct));
        });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/cancel")]
        public Task<IActionResult> Cancel(int id, [FromBody] ReasonDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => { await _billing.CancelAsync(id, dto.Reason, Me, ct); return Ok(await _billing.GetSubscriptionAsync(id, ct)); });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/suspend")]
        public Task<IActionResult> Suspend(int id, [FromBody] ReasonDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => { await _billing.SuspendAsync(id, dto.Reason, Me, ct); return Ok(await _billing.GetSubscriptionAsync(id, ct)); });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/reactivate")]
        public Task<IActionResult> Reactivate(int id, CancellationToken ct) =>
            BillingResults.Run(async () => { await _billing.ReactivateAsync(id, Me, ct); return Ok(await _billing.GetSubscriptionAsync(id, ct)); });

        [PlatformPermission(PlatformPermissionCodes.SubscriptionsManage)]
        [HttpPost("{id:int}/extend-trial")]
        public Task<IActionResult> ExtendTrial(int id, [FromBody] ExtendTrialDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => { await _billing.ExtendTrialAsync(id, dto.Days, Me, ct); return Ok(await _billing.GetSubscriptionAsync(id, ct)); });
    }

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/payments")]
    public class SuperAdminPlatformPaymentsController : ControllerBase
    {
        private readonly SubscriptionBillingService _billing;
        public SuperAdminPlatformPaymentsController(SubscriptionBillingService billing) => _billing = billing;
        private int Me => BillingResults.SuperAdminId(User);

        [PlatformPermission(PlatformPermissionCodes.PaymentsView)]
        [HttpGet]
        public Task<IActionResult> List([FromQuery] PaymentListQuery query, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _billing.ListPaymentsAsync(query, ct)));

        [PlatformPermission(PlatformPermissionCodes.PaymentsView)]
        [HttpGet("{id:int}")]
        public Task<IActionResult> Get(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _billing.GetPaymentAsync(id, null, ct)));

        [PlatformPermission(PlatformPermissionCodes.PaymentsView)]
        [HttpGet("{id:int}/proof")]
        public async Task<IActionResult> Proof(int id, CancellationToken ct)
        {
            var file = await _billing.OpenProofAsync(id, null, ct);
            if (file == null) return NotFound(new { message = "Payment screenshot not found." });
            Response.Headers.CacheControl = "no-store";
            return File(file.Value.Content, file.Value.ContentType);
        }

        [PlatformPermission(PlatformPermissionCodes.PaymentsVerify)]
        [HttpPost("{id:int}/verify")]
        public Task<IActionResult> Verify(int id, [FromBody] VerifyPaymentRequestDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            await _billing.VerifyPaymentAsync(id, dto.BankTransactionConfirmed, Me, ct);
            return Ok(await _billing.GetPaymentAsync(id, null, ct));
        });

        [PlatformPermission(PlatformPermissionCodes.PaymentsReject)]
        [HttpPost("{id:int}/reject")]
        public Task<IActionResult> Reject(int id, [FromBody] ReasonDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            await _billing.RejectPaymentAsync(id, dto.Reason, Me, ct);
            return Ok(await _billing.GetPaymentAsync(id, null, ct));
        });
    }

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/invoices")]
    public class SuperAdminSubscriptionInvoicesController : ControllerBase
    {
        private readonly SubscriptionBillingService _billing;
        public SuperAdminSubscriptionInvoicesController(SubscriptionBillingService billing) => _billing = billing;
        private int Me => BillingResults.SuperAdminId(User);

        [PlatformPermission(PlatformPermissionCodes.InvoicesView)]
        [HttpGet]
        public Task<IActionResult> List([FromQuery] InvoiceListQuery query, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _billing.ListInvoicesAsync(query, ct)));

        [PlatformPermission(PlatformPermissionCodes.InvoicesExport)]
        [HttpGet("export")]
        public Task<IActionResult> Export([FromQuery] InvoiceListQuery query, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var (name, content) = await _billing.ExportInvoicesCsvAsync(query, Me, ct);
            Response.Headers.CacheControl = "no-store";
            return File(content, "text/csv; charset=utf-8", name);
        });

        [PlatformPermission(PlatformPermissionCodes.InvoicesView)]
        [HttpGet("{id:int}")]
        public Task<IActionResult> Get(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _billing.GetInvoiceAsync(id, null, ct)));

        [PlatformPermission(PlatformPermissionCodes.InvoicesView)]
        [HttpGet("{id:int}/download")]
        public Task<IActionResult> Download(int id, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var (pdf, name) = await _billing.InvoicePdfAsync(id, null, ct);
            return File(pdf, "application/pdf", name);
        });

        [PlatformPermission(PlatformPermissionCodes.InvoicesEmail)]
        [HttpPost("{id:int}/email")]
        public Task<IActionResult> Email(int id, CancellationToken ct) =>
            BillingResults.Run(async () => { await _billing.EmailInvoiceAsync(id, Me, ct); return Ok(new { message = "Invoice emailed." }); });
    }

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/revenue")]
    public class SuperAdminRevenueController : ControllerBase
    {
        private readonly IPlatformRevenueService _revenue;
        public SuperAdminRevenueController(IPlatformRevenueService revenue) => _revenue = revenue;

        [PlatformPermission(PlatformPermissionCodes.RevenueView)]
        [HttpGet]
        public Task<IActionResult> Get([FromQuery] int months = 12, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _revenue.GetAsync(months, ct)));

        [PlatformPermission(PlatformPermissionCodes.RevenueView)]
        [HttpGet("monthly")]
        public Task<IActionResult> Monthly([FromQuery] int months = 12, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _revenue.MonthlyAsync(months, ct)));
    }

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/payment-settings")]
    public class SuperAdminPaymentSettingsController : ControllerBase
    {
        private readonly IPlatformPaymentSettingsService _settings;
        public SuperAdminPaymentSettingsController(IPlatformPaymentSettingsService settings) => _settings = settings;
        private int Me => BillingResults.SuperAdminId(User);

        [PlatformPermission(PlatformPermissionCodes.SettingsView)]
        [HttpGet]
        public Task<IActionResult> Get(CancellationToken ct) => BillingResults.Run(async () => Ok(await _settings.GetAsync(ct)));

        [PlatformPermission(PlatformPermissionCodes.SettingsManage)]
        [HttpPut]
        public Task<IActionResult> Update([FromBody] PlatformPaymentSettingsInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _settings.UpdateAsync(dto, Me, ct)));

        [PlatformPermission(PlatformPermissionCodes.SettingsManage)]
        [HttpPost("qr")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(3 * 1024 * 1024)]
        public Task<IActionResult> UploadQr(IFormFile? file, CancellationToken ct) =>
            BillingResults.Run(async () => { await _settings.SetQrCodeAsync(file, Me, ct); return Ok(await _settings.GetAsync(ct)); });

        [PlatformPermission(PlatformPermissionCodes.SettingsView)]
        [HttpGet("qr")]
        public async Task<IActionResult> Qr(CancellationToken ct)
        {
            var qr = await _settings.OpenQrCodeAsync(ct);
            if (qr == null) return NotFound(new { message = "No QR code uploaded." });
            Response.Headers.CacheControl = "no-store";
            return File(qr.Value.Content, qr.Value.ContentType);
        }
    }

    // =====================================================================
    // Organization admin: own subscription only (organization from the token)
    // =====================================================================

    [ApiController]
    [Authorize(Roles = "OrganizationAdmin,Organization")]
    [Route("api/v1/organization/subscription")]
    public class OrganizationSubscriptionController : ControllerBase
    {
        private readonly SubscriptionBillingService _billing;
        private readonly IPlatformPaymentSettingsService _settings;

        public OrganizationSubscriptionController(SubscriptionBillingService billing, IPlatformPaymentSettingsService settings)
        {
            _billing = billing;
            _settings = settings;
        }

        private int Org => Caller.OrganizationId(User) ?? throw new BillingException(403, "NO_ORGANIZATION", "Sign in with your organization account.");
        private BillingActor Actor => BillingActor.OrganizationAdmin(Org);

        [HttpGet]
        public Task<IActionResult> Get(CancellationToken ct) => BillingResults.Run(async () => Ok(await _billing.GetOrganizationSubscriptionAsync(Org, ct)));

        /// <summary>Renew the current plan (or the plan scheduled for renewal).</summary>
        [HttpPost("renew")]
        public Task<IActionResult> Renew([FromBody] RenewDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(OrderDto.From(await _billing.RenewAsync(Org, BillingResults.Cycle(dto.BillingCycle), Actor, ct))));

        /// <summary>Buy or upgrade to a plan (the server decides new / renewal / upgrade).</summary>
        [HttpPost("checkout")]
        public Task<IActionResult> Checkout([FromBody] PlanChoiceDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(OrderDto.From(await _billing.CreateOrderAsync(Org, dto.PlanId, BillingResults.Cycle(dto.BillingCycle), Actor, ct))));

        [HttpPost("downgrade")]
        public Task<IActionResult> Downgrade([FromBody] PlanChoiceDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _billing.ScheduleDowngradeAsync(Org, dto.PlanId, Actor, ct)));

        [HttpPost("orders/{orderId:int}/payment")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public Task<IActionResult> SubmitPayment(int orderId, [FromForm] PaymentProofForm form, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var payment = await _billing.SubmitPaymentAsync(orderId, Org, form.ToInput(), Actor, ct);
            return Ok(await _billing.GetPaymentAsync(payment.PaymentId, Org, ct));
        });

        /// <summary>Whether "Pay online with UPI" (Application Owner's YOUPI merchant) can be offered now.</summary>
        [HttpGet("youpi-availability")]
        public Task<IActionResult> YoupiAvailability(CancellationToken ct) =>
            BillingResults.Run(async () => Ok(new { available = await _billing.IsYoupiAvailableAsync(ct) }));

        /// <summary>Hosted YOUPI checkout for this organization's own order. Finance still verifies the payment.</summary>
        [HttpPost("orders/{orderId:int}/youpi-checkout")]
        public Task<IActionResult> YoupiCheckout(int orderId, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _billing.StartYoupiCheckoutAsync(orderId, Org, "/organization/subscription", ct)));

        [HttpPost("orders/{orderId:int}/cancel")]
        public Task<IActionResult> CancelOrder(int orderId, CancellationToken ct) =>
            BillingResults.Run(async () => { await _billing.CancelOrderAsync(orderId, Org, Actor, ct); return Ok(new { message = "Checkout cancelled." }); });

        [HttpGet("payments")]
        public Task<IActionResult> Payments([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _billing.ListPaymentsAsync(new PaymentListQuery { OrganizationId = Org, Page = page, PageSize = pageSize }, ct)));

        [HttpGet("payments/{paymentId:int}/proof")]
        public async Task<IActionResult> Proof(int paymentId, CancellationToken ct)
        {
            var file = await _billing.OpenProofAsync(paymentId, Org, ct);
            if (file == null) return NotFound(new { message = "Payment screenshot not found." });
            Response.Headers.CacheControl = "no-store";
            return File(file.Value.Content, file.Value.ContentType);
        }

        [HttpGet("invoices")]
        public Task<IActionResult> Invoices([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _billing.ListInvoicesAsync(new InvoiceListQuery { OrganizationId = Org, Page = page, PageSize = pageSize }, ct)));

        [HttpGet("invoices/{invoiceId:int}/download")]
        public Task<IActionResult> DownloadInvoice(int invoiceId, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var (pdf, name) = await _billing.InvoicePdfAsync(invoiceId, Org, ct);
            return File(pdf, "application/pdf", name);
        });

        [HttpGet("qr")]
        public async Task<IActionResult> Qr(CancellationToken ct)
        {
            var qr = await _settings.OpenQrCodeAsync(ct);
            if (qr == null) return NotFound(new { message = "No QR code available." });
            Response.Headers.CacheControl = "no-store";
            return File(qr.Value.Content, qr.Value.ContentType);
        }
    }

    // =====================================================================
    // Public: plans and guest checkout (secured by a private, expiring checkout key)
    // =====================================================================

    [ApiController]
    [AllowAnonymous]
    [Route("api/v1/public")]
    public class PublicSubscriptionController : ControllerBase
    {
        public const string CheckoutKeyHeader = "X-Checkout-Key";
        private readonly SubscriptionBillingService _billing;
        private readonly ISubscriptionPlanService _plans;
        private readonly IPlatformPaymentSettingsService _settings;
        private readonly IOrganizationLifecycleService _lifecycle;
        private readonly WebsiteTemplateService _templates;

        public PublicSubscriptionController(SubscriptionBillingService billing, ISubscriptionPlanService plans, IPlatformPaymentSettingsService settings,
            IOrganizationLifecycleService lifecycle, WebsiteTemplateService templates)
        {
            _billing = billing;
            _plans = plans;
            _settings = settings;
            _lifecycle = lifecycle;
            _templates = templates;
        }

        private string? Key => Request.Headers.TryGetValue(CheckoutKeyHeader, out var value) ? value.ToString() : null;

        [HttpGet("subscription-plans")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> Plans(CancellationToken ct) => BillingResults.Run(async () =>
            Ok(new { plans = await _plans.ListPublicAsync(ct), paymentsAvailable = await _settings.GetCheckoutDetailsAsync(ct) != null }));

        /// <summary>Register the institute and start its subscription checkout. Returns the checkout key once.</summary>
        [HttpPost("subscription-checkout")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        public Task<IActionResult> Start([FromBody] PublicCheckoutDto dto, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var cycle = BillingResults.Cycle(dto.BillingCycle, allowTrial: true);
            await _billing.ValidatePublicSelectionAsync(dto.PlanId, cycle, ct);   // before the institute is created
            dto.RequireWebsiteAddress = true;   // Phase 6D (D3): every public registration chooses its address
            // Phase 6B: the website design must be one the chosen plan includes (checked here, never trusted from the browser).
            dto.ResolvedWebsiteTemplate = await _templates.ResolveForPlanAsync(dto.PlanId, dto.WebsiteTemplate, ct);
            var organization = await _lifecycle.ApplyAsync(dto, ct);   // saves the institute and its Draft website together
            var created = await _billing.CreatePublicCheckoutAsync(organization.OrganizationId, dto.PlanId, cycle, organization.Email, ct);
            return StatusCode(StatusCodes.Status201Created, new
            {
                checkoutKey = created.AccessKey,
                order = OrderDto.From(created.Order),
                organizationName = organization.OrganizationName,
                paymentDetails = cycle == BillingCycle.Trial ? null : await _settings.GetCheckoutDetailsAsync(ct),
            });
        });

        [HttpGet("subscription-checkout/status")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> Status(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var order = await _billing.FindOrderByAccessKeyAsync(Key, ct) ?? throw new BillingException(404, "INVALID_CHECKOUT", "This checkout link is invalid or has expired.");
            var current = await _billing.GetOrderAsync(order.OrderId, ct);
            var payments = await _billing.ListPaymentsAsync(new PaymentListQuery { OrganizationId = order.OrganizationId, PageSize = 10 }, ct);
            return Ok(new
            {
                order = current,
                organizationName = order.Organization!.OrganizationName,
                organizationStatus = order.Organization.Status.ToString(),
                payments = payments.Data.Where(p => p.OrderId == order.OrderId).Select(p => new { p.PaymentId, p.Status, p.Amount, p.SubmittedAt, p.RejectionReason, p.Utr }),
                paymentDetails = order.TotalAmount > 0 ? await _settings.GetCheckoutDetailsAsync(ct) : null,
            });
        });

        [HttpPost("subscription-checkout/payment")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public Task<IActionResult> Pay([FromForm] PaymentProofForm form, CancellationToken ct) => BillingResults.Run(async () =>
        {
            var order = await _billing.FindOrderByAccessKeyAsync(Key, ct) ?? throw new BillingException(404, "INVALID_CHECKOUT", "This checkout link is invalid or has expired.");
            var payment = await _billing.SubmitPaymentAsync(order.OrderId, order.OrganizationId, form.ToInput(), BillingActor.Applicant(order.Organization!.Email), ct);
            return Ok(new { paymentId = payment.PaymentId, status = payment.Status.ToString(), message = "Payment submitted. We'll verify it and email you." });
        });

        [HttpGet("subscription-checkout/youpi-availability")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public Task<IActionResult> YoupiAvailability(CancellationToken ct) => BillingResults.Run(async () =>
        {
            if (await _billing.FindOrderByAccessKeyAsync(Key, ct) == null)
                throw new BillingException(404, "INVALID_CHECKOUT", "This checkout link is invalid or has expired.");
            return Ok(new { available = await _billing.IsYoupiAvailableAsync(ct) });
        });

        [HttpPost("subscription-checkout/youpi")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentWrite)]
        public Task<IActionResult> YoupiCheckout(CancellationToken ct) => BillingResults.Run(async () =>
        {
            var order = await _billing.FindOrderByAccessKeyAsync(Key, ct) ?? throw new BillingException(404, "INVALID_CHECKOUT", "This checkout link is invalid or has expired.");
            return Ok(await _billing.StartYoupiCheckoutAsync(order.OrderId, order.OrganizationId, "/subscription-checkout", ct));
        });

        [HttpGet("subscription-checkout/qr")]
        [EnableRateLimiting(RateLimitPolicies.PublicEnrollmentRead)]
        public async Task<IActionResult> Qr(CancellationToken ct)
        {
            if (await _billing.FindOrderByAccessKeyAsync(Key, ct) == null) return NotFound(new { message = "This checkout link is invalid or has expired." });
            var qr = await _settings.OpenQrCodeAsync(ct);
            if (qr == null) return NotFound(new { message = "No QR code available." });
            Response.Headers.CacheControl = "no-store";
            return File(qr.Value.Content, qr.Value.ContentType);
        }
    }
}
