using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Controllers
{
    public class SetYoupiMerchantEnabledDto { public bool Enabled { get; set; } }

    /// <summary>
    /// Super Admin: link an institute to its own YOUPI merchant for student course fees.
    /// The merchant key and webhook secret are write-only; responses never contain them.
    /// </summary>
    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin/organizations/{organizationId:int}/youpi-merchant")]
    public class SuperAdminOrganizationYoupiController : ControllerBase
    {
        private readonly OrganizationYoupiMerchantService _service;
        private readonly YoupiOptions _options;

        public SuperAdminOrganizationYoupiController(OrganizationYoupiMerchantService service, IOptions<YoupiOptions> options)
        {
            _service = service;
            _options = options.Value;
        }

        private int SuperAdminId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        /// <summary>Full webhook URL to set on the merchant in YOUPI (Youpi:WebhookBaseUrl, else this request's host).</summary>
        private object View(OrganizationYoupiMerchantDto dto)
        {
            var baseUrl = string.IsNullOrWhiteSpace(_options.WebhookBaseUrl) ? $"{Request.Scheme}://{Request.Host}" : _options.WebhookBaseUrl.TrimEnd('/');
            return new
            {
                dto.OrganizationId, dto.Linked, dto.IsEnabled, dto.MerchantId, dto.VerifiedUpiId, dto.InstituteUpiId, dto.UpiMatches,
                dto.LinkedAt, dto.UpdatedAt,
                webhookUrl = dto.WebhookPath == null ? null : baseUrl + dto.WebhookPath,
            };
        }

        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet]
        public Task<IActionResult> Get(int organizationId, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(View(await _service.GetAsync(organizationId, ct))));

        /// <summary>Link or replace the institute's merchant. YOUPI must report the institute's own UPI ID.</summary>
        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        [HttpPut]
        public Task<IActionResult> Link(int organizationId, [FromBody] LinkOrganizationYoupiMerchantDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(View(await _service.LinkAsync(organizationId, dto, SuperAdminId, ct))));

        /// <summary>Turn online UPI for this institute off (or back on) without removing the link.</summary>
        [PlatformPermission(PlatformPermissionCodes.OrganizationsEdit)]
        [HttpPost("enabled")]
        public Task<IActionResult> SetEnabled(int organizationId, [FromBody] SetYoupiMerchantEnabledDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(View(await _service.SetEnabledAsync(organizationId, dto.Enabled, SuperAdminId, ct))));
    }
}
