using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    public class SubscriptionPlanInputDto
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal MonthlyPrice { get; set; }
        public decimal AnnualPrice { get; set; }
        public string? Currency { get; set; }
        public int TrialDays { get; set; }
        public int GraceDays { get; set; }
        public int? MaxStudents { get; set; }
        public int? MaxMentors { get; set; }
        public int? MaxEmployees { get; set; }
        public int? MaxBranches { get; set; }
        public int? MaxCourses { get; set; }
        public int? MaxBatches { get; set; }
        public int? MaxStorageMb { get; set; }
        public decimal DiscountPercent { get; set; }
        public List<string>? Features { get; set; }
        /// <summary>Active or Inactive (archive has its own action).</summary>
        public string? Status { get; set; }
        public int SortOrder { get; set; }
    }

    public class SubscriptionPlanDto
    {
        public int PlanId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal MonthlyPrice { get; set; }
        public decimal AnnualPrice { get; set; }
        public string Currency { get; set; } = "INR";
        public int TrialDays { get; set; }
        public int GraceDays { get; set; }
        public int? MaxStudents { get; set; }
        public int? MaxMentors { get; set; }
        public int? MaxEmployees { get; set; }
        public int? MaxBranches { get; set; }
        public int? MaxCourses { get; set; }
        public int? MaxBatches { get; set; }
        public int? MaxStorageMb { get; set; }
        public decimal DiscountPercent { get; set; }
        public List<string> Features { get; set; } = new();
        public string Status { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public int ActiveSubscribers { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class SubscriptionPlanListDto
    {
        public List<SubscriptionPlanDto> Data { get; set; } = new();
        public int TotalPlans { get; set; }
        public int ActivePlans { get; set; }
        public int InactivePlans { get; set; }
        public int ArchivedPlans { get; set; }
        public int OrganizationsOnPaidPlans { get; set; }
        public int OrganizationsOnTrial { get; set; }
    }

    public interface ISubscriptionPlanService
    {
        Task<SubscriptionPlanListDto> ListAsync(bool includeArchived, CancellationToken ct = default);
        Task<List<SubscriptionPlanDto>> ListPublicAsync(CancellationToken ct = default);
        Task<SubscriptionPlanDto> GetAsync(int planId, CancellationToken ct = default);
        Task<SubscriptionPlanDto> CreateAsync(SubscriptionPlanInputDto dto, int superAdminId, CancellationToken ct = default);
        Task<SubscriptionPlanDto> UpdateAsync(int planId, SubscriptionPlanInputDto dto, int superAdminId, CancellationToken ct = default);
        Task<SubscriptionPlanDto> SetStatusAsync(int planId, SubscriptionPlanStatus status, int superAdminId, CancellationToken ct = default);
        Task<SubscriptionPlanDto> DuplicateAsync(int planId, int superAdminId, CancellationToken ct = default);
        Task<List<SubscriptionPlanInputDto>> SuggestedDefaultsAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Subscription plans. Prices and limits are fully configurable; a price change never
    /// alters existing orders or invoices (they keep their own snapshot). Plans used by any
    /// order or subscription can only be archived, never deleted.
    /// </summary>
    public class SubscriptionPlanService : ISubscriptionPlanService
    {
        private static readonly Regex CodePattern = new("^[A-Z0-9][A-Z0-9_-]{1,29}$", RegexOptions.Compiled);
        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger _audit;
        private readonly TimeProvider _clock;

        public SubscriptionPlanService(ApplicationDbContext db, IPlatformAuditLogger audit, TimeProvider? clock = null)
        {
            _db = db;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public async Task<SubscriptionPlanListDto> ListAsync(bool includeArchived, CancellationToken ct = default)
        {
            var plans = await _db.SubscriptionPlans.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.MonthlyPrice).ToListAsync(ct);
            var subscribers = await ActiveSubscriberCountsAsync(ct);
            var live = await LiveSubscriptionsAsync(ct);

            return new SubscriptionPlanListDto
            {
                Data = plans.Where(p => includeArchived || p.Status != SubscriptionPlanStatus.Archived)
                    .Select(p => ToDto(p, subscribers.GetValueOrDefault(p.PlanId))).ToList(),
                TotalPlans = plans.Count(p => p.Status != SubscriptionPlanStatus.Archived),
                ActivePlans = plans.Count(p => p.Status == SubscriptionPlanStatus.Active),
                InactivePlans = plans.Count(p => p.Status == SubscriptionPlanStatus.Inactive),
                ArchivedPlans = plans.Count(p => p.Status == SubscriptionPlanStatus.Archived),
                OrganizationsOnPaidPlans = live.Where(s => s.Status is SubscriptionStatus.Active or SubscriptionStatus.GracePeriod)
                    .Select(s => s.OrganizationId).Distinct().Count(),
                OrganizationsOnTrial = live.Where(s => s.Status == SubscriptionStatus.Trial).Select(s => s.OrganizationId).Distinct().Count(),
            };
        }

        public async Task<List<SubscriptionPlanDto>> ListPublicAsync(CancellationToken ct = default) =>
            (await _db.SubscriptionPlans.AsNoTracking().Where(p => p.Status == SubscriptionPlanStatus.Active)
                .OrderBy(p => p.SortOrder).ThenBy(p => p.MonthlyPrice).ToListAsync(ct))
            .Select(p => ToDto(p, 0)).ToList();

        public async Task<SubscriptionPlanDto> GetAsync(int planId, CancellationToken ct = default)
        {
            var plan = await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId, ct)
                ?? throw BillingException.NotFound("Plan");
            var counts = await ActiveSubscriberCountsAsync(ct);
            return ToDto(plan, counts.GetValueOrDefault(planId));
        }

        public async Task<SubscriptionPlanDto> CreateAsync(SubscriptionPlanInputDto dto, int superAdminId, CancellationToken ct = default)
        {
            var plan = new SubscriptionPlan { CreatedAt = Now };
            await ApplyAsync(plan, dto, null, ct);
            _db.SubscriptionPlans.Add(plan);
            _audit.Add("Plan.Created", superAdminId, null, $"{plan.Name} ({plan.Code})", "SubscriptionPlan", null);
            await _db.SaveChangesAsync(ct);
            return ToDto(plan, 0);
        }

        public async Task<SubscriptionPlanDto> UpdateAsync(int planId, SubscriptionPlanInputDto dto, int superAdminId, CancellationToken ct = default)
        {
            var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.PlanId == planId, ct) ?? throw BillingException.NotFound("Plan");
            if (plan.Status == SubscriptionPlanStatus.Archived)
                throw new BillingException(409, "PLAN_ARCHIVED", "Archived plans can't be edited. Duplicate it to start a new version.");

            var oldPrices = (plan.MonthlyPrice, plan.AnnualPrice, plan.DiscountPercent);
            await ApplyAsync(plan, dto, planId, ct);
            var priceNote = oldPrices != (plan.MonthlyPrice, plan.AnnualPrice, plan.DiscountPercent)
                ? $"; prices {oldPrices.MonthlyPrice}/{oldPrices.AnnualPrice} → {plan.MonthlyPrice}/{plan.AnnualPrice} (existing orders and invoices unchanged)"
                : string.Empty;
            _audit.Add("Plan.Updated", superAdminId, null, $"{plan.Name} ({plan.Code}){priceNote}", "SubscriptionPlan", planId.ToString());
            await SaveAsync(ct);
            return ToDto(plan, (await ActiveSubscriberCountsAsync(ct)).GetValueOrDefault(planId));
        }

        public async Task<SubscriptionPlanDto> SetStatusAsync(int planId, SubscriptionPlanStatus status, int superAdminId, CancellationToken ct = default)
        {
            var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.PlanId == planId, ct) ?? throw BillingException.NotFound("Plan");
            if (plan.Status == status)
                return ToDto(plan, (await ActiveSubscriberCountsAsync(ct)).GetValueOrDefault(planId));
            if (plan.Status == SubscriptionPlanStatus.Archived)
                throw new BillingException(409, "PLAN_ARCHIVED", "Archived plans can't be changed. Duplicate it to start a new version.");

            plan.Status = status;
            plan.UpdatedAt = Now;
            plan.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            var action = status switch
            {
                SubscriptionPlanStatus.Active => "Plan.Activated",
                SubscriptionPlanStatus.Inactive => "Plan.Deactivated",
                _ => "Plan.Archived"
            };
            // Existing subscribers keep their plan; inactive/archived plans just can't be bought.
            _audit.Add(action, superAdminId, null, $"{plan.Name} ({plan.Code})", "SubscriptionPlan", planId.ToString());
            await SaveAsync(ct);
            return ToDto(plan, (await ActiveSubscriberCountsAsync(ct)).GetValueOrDefault(planId));
        }

        public async Task<SubscriptionPlanDto> DuplicateAsync(int planId, int superAdminId, CancellationToken ct = default)
        {
            var source = await _db.SubscriptionPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == planId, ct) ?? throw BillingException.NotFound("Plan");
            var code = await FreeCodeAsync($"{source.Code}-COPY", ct);
            var copy = new SubscriptionPlan
            {
                Code = code, Name = $"{source.Name} (copy)", Description = source.Description, Currency = source.Currency,
                MonthlyPrice = source.MonthlyPrice, AnnualPrice = source.AnnualPrice, DiscountPercent = source.DiscountPercent,
                TrialDays = source.TrialDays, GraceDays = source.GraceDays, MaxStudents = source.MaxStudents, MaxMentors = source.MaxMentors,
                MaxEmployees = source.MaxEmployees, MaxBranches = source.MaxBranches, MaxCourses = source.MaxCourses,
                MaxBatches = source.MaxBatches, MaxStorageMb = source.MaxStorageMb, FeaturesJson = source.FeaturesJson,
                Status = SubscriptionPlanStatus.Inactive, SortOrder = source.SortOrder + 1, CreatedAt = Now, UpdatedAt = Now,
            };
            _db.SubscriptionPlans.Add(copy);
            _audit.Add("Plan.Created", superAdminId, null, $"{copy.Name} ({copy.Code}) duplicated from {source.Code}", "SubscriptionPlan", null);
            await _db.SaveChangesAsync(ct);
            return ToDto(copy, 0);
        }

        /// <summary>Proposed starting plans (offered in the UI; never created automatically).</summary>
        public async Task<List<SubscriptionPlanInputDto>> SuggestedDefaultsAsync(CancellationToken ct = default)
        {
            var taken = await _db.SubscriptionPlans.Select(p => p.Code).ToListAsync(ct);
            return new List<SubscriptionPlanInputDto>
            {
                new() { Name = "Basic", Code = "BASIC", Description = "For a single-branch training institute.", MonthlyPrice = 1999m, AnnualPrice = 19990m,
                    TrialDays = 14, GraceDays = 7, MaxStudents = 100, MaxMentors = 5, MaxEmployees = 10, MaxBranches = 1, MaxCourses = 20, MaxBatches = 20,
                    MaxStorageMb = 5120, Features = new() { "Courses & batches", "Live classes", "Student portal", "UPI course payments" }, SortOrder = 1 },
                new() { Name = "Professional", Code = "PROFESSIONAL", Description = "For growing academies with several branches.", MonthlyPrice = 4999m, AnnualPrice = 49990m,
                    TrialDays = 14, GraceDays = 7, MaxStudents = 500, MaxMentors = 25, MaxEmployees = 50, MaxBranches = 5, MaxCourses = 100, MaxBatches = 100,
                    MaxStorageMb = 25600, Features = new() { "Everything in Basic", "HR & payroll", "Assessments", "Priority support" }, SortOrder = 2 },
                new() { Name = "Enterprise", Code = "ENTERPRISE", Description = "Large institutes; limits set per agreement.", MonthlyPrice = 9999m, AnnualPrice = 99990m,
                    TrialDays = 14, GraceDays = 15, Features = new() { "Everything in Professional", "Configurable limits", "Dedicated onboarding" }, SortOrder = 3 },
            }.Where(p => !taken.Contains(p.Code)).ToList();
        }

        // ---------------- helpers ----------------

        private async Task ApplyAsync(SubscriptionPlan plan, SubscriptionPlanInputDto dto, int? existingId, CancellationToken ct)
        {
            var errors = new Dictionary<string, string>();
            var name = (dto.Name ?? string.Empty).Trim();
            var code = (dto.Code ?? string.Empty).Trim().ToUpperInvariant();
            var currency = (dto.Currency ?? "INR").Trim().ToUpperInvariant();
            var features = (dto.Features ?? new()).Select(f => f?.Trim()).Where(f => !string.IsNullOrEmpty(f)).Distinct().Take(30).ToList();

            if (name.Length is < 2 or > 100) errors["name"] = "Enter a plan name (2–100 characters).";
            if (!CodePattern.IsMatch(code)) errors["code"] = "Use 2–30 capital letters, numbers, dashes or underscores.";
            if (!Regex.IsMatch(currency, "^[A-Z]{3}$")) errors["currency"] = "Use a 3-letter currency code such as INR.";
            if (dto.MonthlyPrice < 0 || dto.MonthlyPrice > 10_000_000) errors["monthlyPrice"] = "Enter a monthly price between 0 and 1,00,00,000.";
            if (dto.AnnualPrice < 0 || dto.AnnualPrice > 100_000_000) errors["annualPrice"] = "Enter an annual price between 0 and 10,00,00,000.";
            if (decimal.Round(dto.MonthlyPrice, 2) != dto.MonthlyPrice) errors["monthlyPrice"] = "Use at most 2 decimal places.";
            if (decimal.Round(dto.AnnualPrice, 2) != dto.AnnualPrice) errors["annualPrice"] = "Use at most 2 decimal places.";
            if (dto.DiscountPercent is < 0 or > 100) errors["discountPercent"] = "Discount must be between 0 and 100%.";
            if (dto.TrialDays is < 0 or > 90) errors["trialDays"] = "Trial must be 0–90 days.";
            if (dto.GraceDays is < 0 or > 60) errors["graceDays"] = "Grace period must be 0–60 days.";
            if ((dto.Description?.Trim().Length ?? 0) > 1000) errors["description"] = "Keep the description under 1000 characters.";
            if (features.Any(f => f!.Length > 120)) errors["features"] = "Keep each feature under 120 characters.";
            foreach (var (field, value) in new (string, int?)[]
            {
                ("maxStudents", dto.MaxStudents), ("maxMentors", dto.MaxMentors), ("maxEmployees", dto.MaxEmployees), ("maxBranches", dto.MaxBranches),
                ("maxCourses", dto.MaxCourses), ("maxBatches", dto.MaxBatches), ("maxStorageMb", dto.MaxStorageMb),
            })
                if (value is < 0) errors[field] = "Use a positive number, or leave empty for unlimited.";

            SubscriptionPlanStatus status = plan.Status;
            if (!string.IsNullOrWhiteSpace(dto.Status))
            {
                if (!Enum.TryParse(dto.Status, true, out status) || status == SubscriptionPlanStatus.Archived)
                    errors["status"] = "Status must be Active or Inactive.";
            }
            else if (existingId == null) status = SubscriptionPlanStatus.Active;

            if (errors.Count > 0)
                throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);
            if (await _db.SubscriptionPlans.AnyAsync(p => p.Code == code && p.PlanId != (existingId ?? 0), ct))
                throw new BillingException(409, "CODE_IN_USE", "Another plan already uses this code.", new() { ["code"] = "Another plan already uses this code." });

            plan.Name = name;
            plan.Code = code;
            plan.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
            plan.Currency = currency;
            plan.MonthlyPrice = dto.MonthlyPrice;
            plan.AnnualPrice = dto.AnnualPrice;
            plan.DiscountPercent = dto.DiscountPercent;
            plan.TrialDays = dto.TrialDays;
            plan.GraceDays = dto.GraceDays;
            plan.MaxStudents = dto.MaxStudents;
            plan.MaxMentors = dto.MaxMentors;
            plan.MaxEmployees = dto.MaxEmployees;
            plan.MaxBranches = dto.MaxBranches;
            plan.MaxCourses = dto.MaxCourses;
            plan.MaxBatches = dto.MaxBatches;
            plan.MaxStorageMb = dto.MaxStorageMb;
            plan.FeaturesJson = features.Count > 0 ? JsonSerializer.Serialize(features) : null;
            plan.Status = status;
            plan.SortOrder = dto.SortOrder;
            plan.UpdatedAt = Now;
            plan.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        }

        private async Task SaveAsync(CancellationToken ct)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new BillingException(409, "CONCURRENT_UPDATE", "This plan was changed by someone else. Reload and try again.");
            }
        }

        private async Task<string> FreeCodeAsync(string wanted, CancellationToken ct)
        {
            var baseCode = wanted.Length > 26 ? wanted[..26] : wanted;
            var code = baseCode;
            for (var i = 2; await _db.SubscriptionPlans.AnyAsync(p => p.Code == code, ct); i++)
                code = $"{baseCode}{i}";
            return code;
        }

        private async Task<List<Subscription>> LiveSubscriptionsAsync(CancellationToken ct)
        {
            var now = Now;
            return await _db.Subscriptions.AsNoTracking()
                .Where(s => s.PlanId != null && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial || s.Status == SubscriptionStatus.GracePeriod))
                .ToListAsync(ct);
        }

        private async Task<Dictionary<int, int>> ActiveSubscriberCountsAsync(CancellationToken ct) =>
            (await LiveSubscriptionsAsync(ct)).GroupBy(s => s.PlanId!.Value).ToDictionary(g => g.Key, g => g.Select(s => s.OrganizationId).Distinct().Count());

        public static SubscriptionPlanDto ToDto(SubscriptionPlan p, int activeSubscribers) => new()
        {
            PlanId = p.PlanId, Name = p.Name, Code = p.Code, Description = p.Description, MonthlyPrice = p.MonthlyPrice, AnnualPrice = p.AnnualPrice,
            Currency = p.Currency, TrialDays = p.TrialDays, GraceDays = p.GraceDays, MaxStudents = p.MaxStudents, MaxMentors = p.MaxMentors,
            MaxEmployees = p.MaxEmployees, MaxBranches = p.MaxBranches, MaxCourses = p.MaxCourses, MaxBatches = p.MaxBatches,
            MaxStorageMb = p.MaxStorageMb, DiscountPercent = p.DiscountPercent,
            Features = string.IsNullOrEmpty(p.FeaturesJson) ? new() : JsonSerializer.Deserialize<List<string>>(p.FeaturesJson) ?? new(),
            Status = p.Status.ToString(), SortOrder = p.SortOrder, ActiveSubscribers = activeSubscribers, CreatedAt = p.CreatedAt, UpdatedAt = p.UpdatedAt,
        };
    }
}
