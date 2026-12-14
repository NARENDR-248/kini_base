using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Access
{
    public class FeatureDto
    {
        public int FeatureId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsCore { get; set; }
        public bool IsActive { get; set; }
        public int SortOrder { get; set; }
        public int PlanCount { get; set; }
        public int OverrideCount { get; set; }
    }

    public class FeatureInputDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = "Academic";
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public int SortOrder { get; set; }
        public string? Reason { get; set; }
    }

    public class FeatureOverviewDto
    {
        public int TotalFeatures { get; set; }
        public int EnabledFeatures { get; set; }
        public int DisabledFeatures { get; set; }
        public int Plans { get; set; }
        public int OrganizationOverrides { get; set; }
        public List<FeatureDto> Features { get; set; } = new();
    }

    public class PlanFeaturesDto
    {
        public int PlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string PlanCode { get; set; } = string.Empty;
        public List<string> FeatureCodes { get; set; } = new();
    }

    public class PlanFeaturesInputDto
    {
        public List<string> FeatureCodes { get; set; } = new();
        public string? Reason { get; set; }
    }

    public class OrganizationFeatureDto
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public bool Enabled { get; set; }
        public string Source { get; set; } = string.Empty;
        /// <summary>Inherit, Enable or Disable.</summary>
        public string Setting { get; set; } = "Inherit";
        public DateTime? ExpiresAt { get; set; }
        public string? Reason { get; set; }
    }

    public class OrganizationFeaturesDto
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string? OrganizationCode { get; set; }
        public string Policy { get; set; } = string.Empty;
        public string? PlanName { get; set; }
        public List<OrganizationFeatureDto> Features { get; set; } = new();
    }

    public class OverrideInputDto
    {
        public string FeatureCode { get; set; } = string.Empty;
        /// <summary>Inherit (removes the override), Enable or Disable.</summary>
        public string Setting { get; set; } = "Inherit";
        public DateTime? ExpiresAt { get; set; }
        public string? Reason { get; set; }
    }

    public class OrganizationOverridesInputDto
    {
        public List<OverrideInputDto> Changes { get; set; } = new();
        public bool ResetAll { get; set; }
        public string? Reason { get; set; }
    }

    public class LimitDto
    {
        public string Resource { get; set; } = string.Empty;
        public int? Limit { get; set; }
        public int Used { get; set; }
        public string Source { get; set; } = string.Empty;
        /// <summary>The override value stored for this organization: null = use plan, -1 = unlimited.</summary>
        public int? Override { get; set; }
        public bool Enforced { get; set; } = true;
    }

    public class OrganizationLimitsDto
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string Policy { get; set; } = string.Empty;
        public string? PlanName { get; set; }
        public List<LimitDto> Limits { get; set; } = new();
        public string? Reason { get; set; }
    }

    public class LimitsInputDto
    {
        public int? MaxStudents { get; set; }
        public int? MaxMentors { get; set; }
        public int? MaxEmployees { get; set; }
        public int? MaxBranches { get; set; }
        public int? MaxCourses { get; set; }
        public int? MaxBatches { get; set; }
        public int? MaxStorageMb { get; set; }
        public int? MaxConcurrentClasses { get; set; }
        public string? Reason { get; set; }
    }

    public class FeatureHistoryDto
    {
        public long Id { get; set; }
        public string ChangeType { get; set; } = string.Empty;
        public string? FeatureCode { get; set; }
        public int? PlanId { get; set; }
        public string? PlanName { get; set; }
        public int? OrganizationId { get; set; }
        public string? OrganizationName { get; set; }
        public string? PreviousValue { get; set; }
        public string? NewValue { get; set; }
        public string? Reason { get; set; }
        public string? ChangedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Super Admin management of features, plan features, organization overrides and limits.</summary>
    public class FeatureManagementService
    {
        private static readonly Regex CodePattern = new("^[a-z][a-z0-9-]*(\\.[a-z0-9-]+)+$", RegexOptions.Compiled);
        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger _audit;
        private readonly IEntitlementService _entitlements;
        private readonly TimeProvider _clock;

        public FeatureManagementService(ApplicationDbContext db, IPlatformAuditLogger audit, IEntitlementService entitlements, TimeProvider? clock = null)
        {
            _db = db;
            _audit = audit;
            _entitlements = entitlements;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        // ---------------- Catalogue ----------------

        public async Task<FeatureOverviewDto> OverviewAsync(CancellationToken ct = default)
        {
            var now = Now;
            var features = await _db.PlatformFeatures.AsNoTracking().OrderBy(f => f.Category).ThenBy(f => f.SortOrder).Select(f => new FeatureDto
            {
                FeatureId = f.FeatureId, Code = f.Code, Name = f.Name, Category = f.Category.ToString(), Description = f.Description,
                IsCore = f.IsCore, IsActive = f.IsActive, SortOrder = f.SortOrder,
                PlanCount = _db.PlanFeatures.Count(p => p.FeatureId == f.FeatureId),
                OverrideCount = _db.OrganizationFeatureOverrides.Count(o => o.FeatureId == f.FeatureId && (o.ExpiresAt == null || o.ExpiresAt > now)),
            }).ToListAsync(ct);
            return new FeatureOverviewDto
            {
                Features = features, TotalFeatures = features.Count, EnabledFeatures = features.Count(f => f.IsActive || f.IsCore),
                DisabledFeatures = features.Count(f => !f.IsActive && !f.IsCore),
                Plans = await _db.SubscriptionPlans.CountAsync(p => p.Status != SubscriptionPlanStatus.Archived, ct),
                OrganizationOverrides = await _db.OrganizationFeatureOverrides.CountAsync(o => o.ExpiresAt == null || o.ExpiresAt > now, ct),
            };
        }

        public async Task<FeatureDto> CreateAsync(FeatureInputDto dto, int adminId, CancellationToken ct = default)
        {
            var (code, name, category) = Validate(dto);
            if (await _db.PlatformFeatures.AnyAsync(f => f.Code == code, ct))
                throw new BillingException(409, "CODE_IN_USE", "Another feature already uses this code.", new() { ["code"] = "Another feature already uses this code." });
            var f = new PlatformFeature { Code = code, Name = name, Category = category, Description = Trim(dto.Description, 500), IsActive = dto.IsActive, SortOrder = dto.SortOrder, CreatedAt = Now, UpdatedAt = Now };
            _db.PlatformFeatures.Add(f);
            History("Feature", f, null, null, null, $"created: {name} ({category}){(dto.IsActive ? "" : ", disabled")}", dto.Reason, adminId);
            _audit.Add("Feature.Created", adminId, null, $"{code}: {name}", "PlatformFeature", null);
            await _db.SaveChangesAsync(ct);
            _entitlements.InvalidateAll();
            return (await OverviewAsync(ct)).Features.First(x => x.Code == code);
        }

        public async Task<FeatureDto> UpdateAsync(int featureId, FeatureInputDto dto, int adminId, CancellationToken ct = default)
        {
            var f = await _db.PlatformFeatures.FirstOrDefaultAsync(x => x.FeatureId == featureId, ct) ?? throw BillingException.NotFound("Feature");
            var (_, name, category) = Validate(dto, with_code: f.Code);
            if (f.IsCore && !dto.IsActive)
                throw new BillingException(409, "CORE_FEATURE", "Core features are always on and can't be disabled.");
            var before = $"{f.Name} · {f.Category} · {(f.IsActive ? "enabled" : "disabled")}";
            f.Name = name;
            f.Category = category;
            f.Description = Trim(dto.Description, 500);
            f.IsActive = dto.IsActive;
            f.SortOrder = dto.SortOrder;
            f.UpdatedAt = Now;
            var after = $"{f.Name} · {f.Category} · {(f.IsActive ? "enabled" : "disabled")}";
            if (before == after && f.Description == dto.Description) return (await OverviewAsync(ct)).Features.First(x => x.FeatureId == featureId);
            History("Feature", f, null, null, before, after, dto.Reason, adminId);
            _audit.Add(dto.IsActive ? "Feature.Updated" : "Feature.Disabled", adminId, null, $"{f.Code}: {before} → {after}", "PlatformFeature", featureId.ToString());
            await _db.SaveChangesAsync(ct);
            _entitlements.InvalidateAll();
            return (await OverviewAsync(ct)).Features.First(x => x.FeatureId == featureId);
        }

        private static (string Code, string Name, FeatureCategory Category) Validate(FeatureInputDto dto, string? with_code = null)
        {
            var errors = new Dictionary<string, string>();
            var code = with_code ?? (dto.Code ?? string.Empty).Trim().ToLowerInvariant();
            var name = (dto.Name ?? string.Empty).Trim();
            if (with_code == null && (!CodePattern.IsMatch(code) || code.Length > 60)) errors["code"] = "Use lower-case words separated by dots, e.g. hr.payroll.";
            if (name.Length is < 2 or > 100) errors["name"] = "Enter a name (2–100 characters).";
            if (!Enum.TryParse<FeatureCategory>(dto.Category, true, out var category)) errors["category"] = "Choose Academic, Administration, HR, Advanced or Website.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);
            return (code, name, category);
        }

        // ---------------- Plan features ----------------

        public async Task<PlanFeaturesDto> PlanFeaturesAsync(int planId, CancellationToken ct = default)
        {
            var plan = await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId, ct) ?? throw BillingException.NotFound("Plan");
            return new PlanFeaturesDto
            {
                PlanId = plan.PlanId, PlanName = plan.Name, PlanCode = plan.Code,
                FeatureCodes = await _db.PlanFeatures.AsNoTracking().Where(p => p.PlanId == planId).Select(p => p.Feature!.Code).OrderBy(c => c).ToListAsync(ct),
            };
        }

        /// <summary>
        /// Replaces a plan's features. Additions apply to subscribers at once; removals apply to new
        /// purchases now and to current subscribers at their next renewal (decision D6), because each
        /// paid period keeps a copy of the features it was bought with.
        /// </summary>
        public async Task<PlanFeaturesDto> SetPlanFeaturesAsync(int planId, PlanFeaturesInputDto dto, int adminId, CancellationToken ct = default)
        {
            var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.PlanId == planId, ct) ?? throw BillingException.NotFound("Plan");
            var wanted = (dto.FeatureCodes ?? new()).Select(c => c.Trim().ToLowerInvariant()).Distinct().ToHashSet();
            var features = await _db.PlatformFeatures.Where(f => wanted.Contains(f.Code)).ToListAsync(ct);
            var unknown = wanted.Except(features.Select(f => f.Code)).ToList();
            if (unknown.Count > 0) throw BillingException.Invalid("featureCodes", $"Unknown feature codes: {string.Join(", ", unknown)}.");

            var current = await _db.PlanFeatures.Where(p => p.PlanId == planId).Include(p => p.Feature).ToListAsync(ct);
            var removed = current.Where(p => !wanted.Contains(p.Feature!.Code)).ToList();
            var addedFeatures = features.Where(f => current.All(c => c.FeatureId != f.FeatureId)).ToList();
            if (removed.Count == 0 && addedFeatures.Count == 0) return await PlanFeaturesAsync(planId, ct);

            _db.PlanFeatures.RemoveRange(removed);
            foreach (var f in addedFeatures) _db.PlanFeatures.Add(new PlanFeature { PlanId = planId, FeatureId = f.FeatureId, CreatedAt = Now });
            foreach (var r in removed) History("PlanFeature", r.Feature!, planId, null, "included", "removed (current subscribers keep it until renewal)", dto.Reason, adminId);
            foreach (var a in addedFeatures) History("PlanFeature", a, planId, null, "not included", "included", dto.Reason, adminId);
            _audit.Add("Plan.FeaturesChanged", adminId, null,
                $"{plan.Name}: +{string.Join(", ", addedFeatures.Select(f => f.Code))} −{string.Join(", ", removed.Select(r => r.Feature!.Code))}".Trim(), "SubscriptionPlan", planId.ToString());
            await _db.SaveChangesAsync(ct);
            _entitlements.InvalidateAll();
            return await PlanFeaturesAsync(planId, ct);
        }

        // ---------------- Organization overrides ----------------

        public async Task<OrganizationFeaturesDto> OrganizationFeaturesAsync(int organizationId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct) ?? throw BillingException.NotFound("Organization");
            var ent = await EntitlementService.EvaluateAsync(_db, organizationId, Now, ct);
            var overrides = await _db.OrganizationFeatureOverrides.AsNoTracking().Where(o => o.OrganizationId == organizationId)
                .Select(o => new { o.Feature!.Code, o.Mode, o.ExpiresAt, o.Reason }).ToListAsync(ct);
            return new OrganizationFeaturesDto
            {
                OrganizationId = org.OrganizationId, OrganizationName = org.OrganizationName, OrganizationCode = org.OrganizationCode,
                Policy = org.SubscriptionPolicy.ToString(), PlanName = ent.PlanName,
                Features = ent.Features.Values.Select(f =>
                {
                    var ov = overrides.FirstOrDefault(o => o.Code == f.Code);
                    var expired = ov?.ExpiresAt is { } e && e <= Now;
                    return new OrganizationFeatureDto
                    {
                        Code = f.Code, Name = f.Name, Category = f.Category.ToString(), Enabled = f.Enabled, Source = f.Source.ToString(),
                        Setting = ov == null || expired ? "Inherit" : ov.Mode.ToString(), ExpiresAt = expired ? null : ov?.ExpiresAt, Reason = ov?.Reason,
                    };
                }).ToList(),
            };
        }

        public async Task<OrganizationFeaturesDto> SetOverridesAsync(int organizationId, OrganizationOverridesInputDto dto, int adminId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct) ?? throw BillingException.NotFound("Organization");
            var reason = (dto.Reason ?? string.Empty).Trim();
            if (reason.Length is < 5 or > 500) throw BillingException.Invalid("reason", "Give a reason of 5 to 500 characters.");
            var existing = await _db.OrganizationFeatureOverrides.Include(o => o.Feature).Where(o => o.OrganizationId == organizationId).ToListAsync(ct);

            if (dto.ResetAll)
            {
                foreach (var o in existing) History("Override", o.Feature!, null, organizationId, Describe(o), "Inherit (reset to plan)", reason, adminId);
                _db.OrganizationFeatureOverrides.RemoveRange(existing);
                _audit.Add("Feature.OverridesReset", adminId, null, $"{org.OrganizationName}: {existing.Count} overrides removed. {reason}", "Organization", organizationId.ToString());
            }
            else
            {
                foreach (var change in dto.Changes ?? new())
                {
                    var code = (change.FeatureCode ?? string.Empty).Trim().ToLowerInvariant();
                    var feature = await _db.PlatformFeatures.FirstOrDefaultAsync(f => f.Code == code, ct) ?? throw BillingException.Invalid("featureCode", $"Unknown feature {code}.");
                    if (feature.IsCore) throw BillingException.Invalid("featureCode", $"{feature.Name} is a core feature and is always on.");
                    if (!Enum.TryParse<FeatureOverrideMode>(change.Setting, true, out var mode) && !string.Equals(change.Setting, "Inherit", StringComparison.OrdinalIgnoreCase))
                        throw BillingException.Invalid("setting", "Setting must be Inherit, Enable or Disable.");
                    if (change.ExpiresAt is { } exp && exp <= Now) throw BillingException.Invalid("expiresAt", "The expiry must be in the future.");

                    var row = existing.FirstOrDefault(o => o.FeatureId == feature.FeatureId);
                    var before = row == null ? "Inherit" : Describe(row);
                    if (string.Equals(change.Setting, "Inherit", StringComparison.OrdinalIgnoreCase))
                    {
                        if (row == null) continue;
                        _db.OrganizationFeatureOverrides.Remove(row);
                        History("Override", feature, null, organizationId, before, "Inherit", reason, adminId);
                        continue;
                    }
                    if (row == null)
                    {
                        row = new OrganizationFeatureOverride { OrganizationId = organizationId, FeatureId = feature.FeatureId, CreatedAt = Now, CreatedBy = adminId };
                        _db.OrganizationFeatureOverrides.Add(row);
                        existing.Add(row);
                    }
                    row.Mode = mode;
                    row.ExpiresAt = change.ExpiresAt;
                    row.Reason = reason;
                    row.UpdatedAt = Now;
                    row.Feature = feature;
                    var after = Describe(row);
                    if (after == before) continue;
                    History("Override", feature, null, organizationId, before, after, reason, adminId);
                    _audit.Add("Feature.Override", adminId, null, $"{org.OrganizationName}: {feature.Code} {before} → {after}. {reason}", "Organization", organizationId.ToString());
                }
            }
            await _db.SaveChangesAsync(ct);
            _entitlements.Invalidate(organizationId);
            return await OrganizationFeaturesAsync(organizationId, ct);
        }

        private static string Describe(OrganizationFeatureOverride o) =>
            o.Mode + (o.ExpiresAt is { } e ? $" until {e:yyyy-MM-dd HH:mm} UTC" : string.Empty);

        // ---------------- Usage limits ----------------

        public async Task<OrganizationLimitsDto> LimitsAsync(int organizationId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct) ?? throw BillingException.NotFound("Organization");
            var states = await UsageLimitRules.EvaluateAsync(_db, organizationId, withUsage: true, ct);
            var ov = await _db.OrganizationUsageLimits.AsNoTracking().FirstOrDefaultAsync(l => l.OrganizationId == organizationId, ct);
            var planName = await _db.Subscriptions.Where(s => s.OrganizationId == organizationId).OrderByDescending(s => s.SubscriptionId).Select(s => s.PlanName).FirstOrDefaultAsync(ct);
            var plan = await _db.Subscriptions.Where(s => s.OrganizationId == organizationId).OrderByDescending(s => s.SubscriptionId).Select(s => s.Plan).FirstOrDefaultAsync(ct);
            var list = states.Select(s => new LimitDto
            {
                Resource = s.Resource.ToString(), Limit = s.Limit, Used = s.Used, Source = s.Source,
                Override = s.Resource switch
                {
                    LimitedResource.Students => ov?.MaxStudents, LimitedResource.Mentors => ov?.MaxMentors, LimitedResource.Employees => ov?.MaxEmployees,
                    LimitedResource.Branches => ov?.MaxBranches, LimitedResource.Courses => ov?.MaxCourses, _ => ov?.MaxBatches,
                },
            }).ToList();
            // Decision D9: shown and configurable, not measured or enforced.
            list.Add(new LimitDto { Resource = "StorageMb", Limit = ov?.MaxStorageMb is int sm ? (sm == -1 ? null : sm) : plan?.MaxStorageMb, Override = ov?.MaxStorageMb, Source = "Display only (not measured)", Enforced = false });
            list.Add(new LimitDto { Resource = "ConcurrentClasses", Limit = ov?.MaxConcurrentClasses is int mc && mc != -1 ? mc : null, Override = ov?.MaxConcurrentClasses, Source = "Display only (not measured)", Enforced = false });
            return new OrganizationLimitsDto
            {
                OrganizationId = organizationId, OrganizationName = org.OrganizationName, Policy = org.SubscriptionPolicy.ToString(),
                PlanName = planName, Limits = list, Reason = ov?.Reason,
            };
        }

        public async Task<OrganizationLimitsDto> SetLimitsAsync(int organizationId, LimitsInputDto dto, int adminId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct) ?? throw BillingException.NotFound("Organization");
            var reason = (dto.Reason ?? string.Empty).Trim();
            if (reason.Length is < 5 or > 500) throw BillingException.Invalid("reason", "Give a reason of 5 to 500 characters.");
            var values = new Dictionary<string, int?>
            {
                ["MaxStudents"] = dto.MaxStudents, ["MaxMentors"] = dto.MaxMentors, ["MaxEmployees"] = dto.MaxEmployees, ["MaxBranches"] = dto.MaxBranches,
                ["MaxCourses"] = dto.MaxCourses, ["MaxBatches"] = dto.MaxBatches, ["MaxStorageMb"] = dto.MaxStorageMb, ["MaxConcurrentClasses"] = dto.MaxConcurrentClasses,
            };
            foreach (var (k, v) in values)
                if (v is < -1) throw BillingException.Invalid(char.ToLowerInvariant(k[0]) + k[1..], "Use a number of 0 or more, -1 for unlimited, or leave empty to use the plan.");

            var row = await _db.OrganizationUsageLimits.FirstOrDefaultAsync(l => l.OrganizationId == organizationId, ct);
            var before = row == null ? "plan defaults" : Snapshot(row);
            row ??= _db.OrganizationUsageLimits.Add(new OrganizationUsageLimit { OrganizationId = organizationId }).Entity;
            row.MaxStudents = dto.MaxStudents;
            row.MaxMentors = dto.MaxMentors;
            row.MaxEmployees = dto.MaxEmployees;
            row.MaxBranches = dto.MaxBranches;
            row.MaxCourses = dto.MaxCourses;
            row.MaxBatches = dto.MaxBatches;
            row.MaxStorageMb = dto.MaxStorageMb;
            row.MaxConcurrentClasses = dto.MaxConcurrentClasses;
            row.Reason = reason;
            row.UpdatedBy = adminId;
            row.UpdatedAt = Now;
            row.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            var after = Snapshot(row);
            _db.FeatureChangeHistories.Add(new FeatureChangeHistory { ChangeType = "Limit", OrganizationId = organizationId, PreviousValue = before, NewValue = after, Reason = reason, ChangedBy = adminId, CreatedAt = Now });
            _audit.Add("Limits.Updated", adminId, null, $"{org.OrganizationName}: {before} → {after}. {reason}", "Organization", organizationId.ToString());
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new BillingException(409, "CONCURRENT_UPDATE", "These limits were changed by someone else. Reload and try again.");
            }
            return await LimitsAsync(organizationId, ct);
        }

        private static string Snapshot(OrganizationUsageLimit l)
        {
            static string V(int? v) => v == null ? "plan" : v == -1 ? "unlimited" : v.ToString()!;
            return $"students {V(l.MaxStudents)}, mentors {V(l.MaxMentors)}, employees {V(l.MaxEmployees)}, branches {V(l.MaxBranches)}, courses {V(l.MaxCourses)}, batches {V(l.MaxBatches)}, storage {V(l.MaxStorageMb)} MB, classes {V(l.MaxConcurrentClasses)}";
        }

        // ---------------- History ----------------

        public async Task<PagedDto<FeatureHistoryDto>> HistoryAsync(int? organizationId, int? planId, int page, int pageSize, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var q = _db.FeatureChangeHistories.AsNoTracking().AsQueryable();
            if (organizationId is int o) q = q.Where(h => h.OrganizationId == o);
            if (planId is int p) q = q.Where(h => h.PlanId == p);
            var total = await q.CountAsync(ct);
            var rows = await q.OrderByDescending(h => h.CreatedAt).ThenByDescending(h => h.Id).Skip((page - 1) * pageSize).Take(pageSize)
                .Select(h => new FeatureHistoryDto
                {
                    Id = h.Id, ChangeType = h.ChangeType, FeatureCode = h.FeatureCode, PlanId = h.PlanId,
                    PlanName = _db.SubscriptionPlans.Where(x => x.PlanId == h.PlanId).Select(x => x.Name).FirstOrDefault(),
                    OrganizationId = h.OrganizationId,
                    OrganizationName = _db.Organizations.Where(x => x.OrganizationId == h.OrganizationId).Select(x => x.OrganizationName).FirstOrDefault(),
                    PreviousValue = h.PreviousValue, NewValue = h.NewValue, Reason = h.Reason,
                    ChangedBy = _db.SuperAdmins.Where(a => a.SuperAdminId == h.ChangedBy).Select(a => a.Email).FirstOrDefault(),
                    CreatedAt = h.CreatedAt,
                }).ToListAsync(ct);
            return new PagedDto<FeatureHistoryDto> { Data = rows, TotalRecords = total, Page = page, PageSize = pageSize };
        }

        private void History(string type, PlatformFeature feature, int? planId, int? organizationId, string? before, string? after, string? reason, int adminId) =>
            _db.FeatureChangeHistories.Add(new FeatureChangeHistory
            {
                ChangeType = type, FeatureId = feature.FeatureId == 0 ? null : feature.FeatureId, FeatureCode = feature.Code, PlanId = planId,
                OrganizationId = organizationId, PreviousValue = before, NewValue = after, Reason = Trim(reason, 500), ChangedBy = adminId, CreatedAt = Now,
            });

        private static string? Trim(string? s, int max)
        {
            var t = s?.Trim();
            return string.IsNullOrEmpty(t) ? null : t.Length > max ? t[..max] : t;
        }
    }
}
