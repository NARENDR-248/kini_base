using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Controllers
{
    public class RolePermissionsInputDto { public List<string> Permissions { get; set; } = new(); }
    public class ActiveInputDto { public bool IsActive { get; set; } }

    // =====================================================================
    // Super Admin: features, plan features, organization overrides, limits
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin")]
    public class SuperAdminFeaturesController : ControllerBase
    {
        private readonly FeatureManagementService _features;
        public SuperAdminFeaturesController(FeatureManagementService features) => _features = features;
        private int Me => BillingResults.SuperAdminId(User);

        [HttpGet("features")]
        [PlatformPermission(P.FeaturesView)]
        public Task<IActionResult> List(CancellationToken ct) => BillingResults.Run(async () => Ok(await _features.OverviewAsync(ct)));

        [HttpPost("features")]
        [PlatformPermission(P.FeaturesManage)]
        public Task<IActionResult> Create([FromBody] FeatureInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(201, await _features.CreateAsync(dto, Me, ct)));

        [HttpPut("features/{id:int}")]
        [PlatformPermission(P.FeaturesManage)]
        public Task<IActionResult> Update(int id, [FromBody] FeatureInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _features.UpdateAsync(id, dto, Me, ct)));

        [HttpGet("features/history")]
        [PlatformPermission(P.FeaturesView)]
        public Task<IActionResult> History([FromQuery] int? organizationId, [FromQuery] int? planId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
            BillingResults.Run(async () => Ok(await _features.HistoryAsync(organizationId, planId, page, pageSize, ct)));

        [HttpGet("plans/{id:int}/features")]
        [PlatformPermission(P.FeaturesView)]
        public Task<IActionResult> PlanFeatures(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _features.PlanFeaturesAsync(id, ct)));

        [HttpPut("plans/{id:int}/features")]
        [PlatformPermission(P.FeaturesManage)]
        public Task<IActionResult> SetPlanFeatures(int id, [FromBody] PlanFeaturesInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _features.SetPlanFeaturesAsync(id, dto, Me, ct)));

        [HttpGet("organizations/{id:int}/features")]
        [PlatformPermission(P.FeaturesView)]
        public Task<IActionResult> OrganizationFeatures(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _features.OrganizationFeaturesAsync(id, ct)));

        [HttpPut("organizations/{id:int}/features")]
        [PlatformPermission(P.FeaturesManage)]
        public Task<IActionResult> SetOrganizationFeatures(int id, [FromBody] OrganizationOverridesInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _features.SetOverridesAsync(id, dto, Me, ct)));

        [HttpGet("organizations/{id:int}/usage")]
        [PlatformPermission(P.FeaturesView)]
        public Task<IActionResult> Usage(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _features.LimitsAsync(id, ct)));

        [HttpGet("organizations/{id:int}/limits")]
        [PlatformPermission(P.FeaturesView)]
        public Task<IActionResult> Limits(int id, CancellationToken ct) => BillingResults.Run(async () => Ok(await _features.LimitsAsync(id, ct)));

        [HttpPut("organizations/{id:int}/limits")]
        [PlatformPermission(P.FeaturesManage)]
        public Task<IActionResult> SetLimits(int id, [FromBody] LimitsInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _features.SetLimitsAsync(id, dto, Me, ct)));
    }

    // =====================================================================
    // Super Admin: platform roles, permissions and users
    // =====================================================================

    [ApiController]
    [Authorize(Roles = JwtService.SuperAdminRole)]
    [Route("api/v1/super-admin")]
    public class SuperAdminRolesController : ControllerBase
    {
        private readonly PlatformRoleService _roles;
        public SuperAdminRolesController(PlatformRoleService roles) => _roles = roles;
        private int Me => BillingResults.SuperAdminId(User);

        /// <summary>The signed-in platform user's own roles and permissions (drives the sidebar and guards).</summary>
        [HttpGet("me/permissions")]
        public Task<IActionResult> MyPermissions(CancellationToken ct) => BillingResults.Run(async () => Ok(await _roles.MeAsync(Me, ct)));

        [HttpGet("permissions")]
        [PlatformPermission(P.RolesView)]
        public Task<IActionResult> Permissions(CancellationToken ct) => BillingResults.Run(async () => Ok(await _roles.PermissionCatalogAsync(ct)));

        [HttpGet("roles")]
        [PlatformPermission(P.RolesView)]
        public Task<IActionResult> Roles(CancellationToken ct) => BillingResults.Run(async () => Ok(await _roles.RolesAsync(ct)));

        [HttpPost("roles")]
        [PlatformPermission(P.RolesManage)]
        public Task<IActionResult> CreateRole([FromBody] PlatformRoleInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(201, await _roles.CreateRoleAsync(dto, Me, ct)));

        [HttpPut("roles/{id:int}")]
        [PlatformPermission(P.RolesManage)]
        public Task<IActionResult> UpdateRole(int id, [FromBody] PlatformRoleInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _roles.UpdateRoleAsync(id, dto, Me, ct)));

        [HttpGet("roles/{id:int}/permissions")]
        [PlatformPermission(P.RolesView)]
        public Task<IActionResult> RolePermissions(int id, CancellationToken ct) =>
            BillingResults.Run(async () => Ok((await _roles.RolesAsync(ct)).FirstOrDefault(r => r.RoleId == id)?.Permissions ?? throw BillingException.NotFound("Role")));

        [HttpPut("roles/{id:int}/permissions")]
        [PlatformPermission(P.RolesManage)]
        public Task<IActionResult> SetRolePermissions(int id, [FromBody] RolePermissionsInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _roles.SetPermissionsAsync(id, dto.Permissions ?? new(), Me, ct)));

        [HttpGet("platform-users")]
        [PlatformPermission(P.PlatformUsersView)]
        public Task<IActionResult> Users(CancellationToken ct) => BillingResults.Run(async () => Ok(await _roles.UsersAsync(Me, ct)));

        [HttpPost("platform-users")]
        [PlatformPermission(P.PlatformUsersManage)]
        public Task<IActionResult> CreateUser([FromBody] PlatformUserInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(201, await _roles.CreateUserAsync(dto, Me, ct)));

        [HttpPost("platform-users/{id:int}/roles")]
        [PlatformPermission(P.PlatformUsersManage)]
        public Task<IActionResult> SetUserRoles(int id, [FromBody] PlatformUserRolesInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _roles.SetUserRolesAsync(id, dto, Me, ct)));

        [HttpPost("platform-users/{id:int}/active")]
        [PlatformPermission(P.PlatformUsersManage)]
        public Task<IActionResult> SetUserActive(int id, [FromBody] ActiveInputDto dto, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _roles.SetUserActiveAsync(id, dto.IsActive, Me, ct)));
    }

    // =====================================================================
    // Organization users: their own effective features and limits
    // =====================================================================

    [ApiController]
    [Authorize]
    [Route("api/v1/organization")]
    public class OrganizationAccessController : ControllerBase
    {
        private readonly IEntitlementService _entitlements;
        private readonly ISubscriptionAccessCache _access;

        public OrganizationAccessController(IEntitlementService entitlements, ISubscriptionAccessCache access)
        {
            _entitlements = entitlements;
            _access = access;
        }

        /// <summary>Enabled feature codes (for the sidebar and route guards), subscription access and limits. Organization from the token.</summary>
        [HttpGet("features")]
        public async Task<IActionResult> Features(CancellationToken ct)
        {
            if (Caller.OrganizationId(User) is not int org) return Forbid();
            var e = await _entitlements.GetAsync(org, ct);
            return Ok(new
            {
                organizationId = org,
                policy = e.Policy.ToString(),
                planName = e.PlanName,
                access = (await _access.GetAsync(org, ct)).ToString(),
                enabled = e.EnabledCodes.OrderBy(c => c).ToList(),
                features = e.Features.Values.Select(f => new { f.Code, f.Name, category = f.Category.ToString(), f.Enabled }),
            });
        }

        [HttpGet("usage")]
        [Authorize(Roles = "OrganizationAdmin,Organization")]
        public async Task<IActionResult> Usage(CancellationToken ct)
        {
            if (Caller.OrganizationId(User) is not int org) return Forbid();
            var limits = await _entitlements.LimitsAsync(org, withUsage: true, ct);
            return Ok(limits.Select(l => new { resource = l.Resource.ToString(), l.Limit, l.Used, l.Source }));
        }
    }
}
