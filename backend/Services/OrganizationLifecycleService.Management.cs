using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.DTOs.Organization;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    // ---------------- Phase 3 DTOs ----------------

    public class PagedResultDto<T>
    {
        public List<T> Data { get; set; } = new();
        public int TotalRecords { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public class OrganizationStatisticsDto
    {
        public int Branches { get; set; }
        public int Departments { get; set; }
        public int Students { get; set; }
        public int ActiveStudents { get; set; }
        public int Mentors { get; set; }
        public int ActiveMentors { get; set; }
        public int Employees { get; set; }
        public int ActiveEmployees { get; set; }
        public int Courses { get; set; }
        public int PublicCourses { get; set; }
        public int Batches { get; set; }
        public int ActiveBatches { get; set; }
        public int LiveClasses { get; set; }
        public string? PlanName { get; set; }
        public DateTime? PlanExpiresAt { get; set; }
        public bool PlanActive { get; set; }
        public DateTime? LastActivityAt { get; set; }
    }

    public class OrganizationActivityDto
    {
        public long Id { get; set; }
        public string Action { get; set; } = string.Empty;
        public string ActorType { get; set; } = string.Empty;
        public string? ActorEmail { get; set; }
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// Phase 3 organization management for the Super Admin: edit, archive, the
    /// details-page tabs, CSV export and logo. Every action is audited; values that
    /// could be secrets (password and token hashes) are never read into a response,
    /// an export or a log.
    /// </summary>
    public partial class OrganizationLifecycleService
    {
        public const int MaxExportRows = 10_000;
        private const string LogoUrlPrefix = "/uploads/organization-logos/";
        private static readonly Regex CodePattern = new("^[A-Z0-9][A-Z0-9-]{1,29}$", RegexOptions.Compiled);
        private static readonly Regex CurrencyPattern = new("^[A-Z]{3}$", RegexOptions.Compiled);

        // ================= Validation shared by register, create and edit =================

        private sealed record ProfileValues(
            string Name, string Owner, string Email, string Phone, string Website, string? Gst,
            string? City, string? State, string? Address, string Industry, string Country,
            string? Code, string? Type, string? Description, string? AltPhone, string? Pin,
            string TimeZone, string Currency)
        {
            public void ApplyTo(Organization o)
            {
                o.OrganizationName = Name;
                o.OwnerName = Owner;
                o.Email = Email;
                o.Phone = Phone;
                o.Website = Website;
                o.GstNumber = Gst;
                o.City = City;
                o.State = State;
                o.Address = Address;
                o.Industry = Industry;
                o.Country = Country;
                if (Code != null) o.OrganizationCode = Code;   // never cleared once issued
                o.OrganizationType = Type;
                o.Description = Description;
                o.AlternatePhone = AltPhone;
                o.PinCode = Pin;
                o.TimeZone = TimeZone;
                o.Currency = Currency;
            }
        }

        private static string? Clean(string? s, int max)
        {
            var t = s?.Trim();
            return string.IsNullOrEmpty(t) ? null : (t.Length > max ? t[..max] : t);
        }

        private static string Digits(string? s) => new((s ?? string.Empty).Where(char.IsDigit).ToArray());

        private async Task<ProfileValues> ValidateProfileAsync(OrganizationApplicationDto dto, int? existingId, CancellationToken ct)
        {
            var errors = new Dictionary<string, string>();
            var name = (dto.OrganizationName ?? string.Empty).Trim();
            var owner = (dto.OwnerName ?? string.Empty).Trim();
            var email = (dto.Email ?? string.Empty).Trim().ToLowerInvariant();
            var phone = Digits(dto.Phone);
            var altPhone = Digits(dto.AlternatePhone);
            var pin = Digits(dto.PinCode);
            var code = Clean(dto.OrganizationCode, 40)?.ToUpperInvariant();
            var timeZone = Clean(dto.TimeZone, 100) ?? "Asia/Kolkata";
            var currency = (Clean(dto.Currency, 10) ?? "INR").ToUpperInvariant();

            if (name.Length is < 2 or > 150) errors["organizationName"] = "Enter the institute name.";
            if (owner.Length is < 2 or > 150) errors["ownerName"] = "Enter the owner's full name.";
            if (!IsEmail(email)) errors["email"] = "Enter a valid official email address.";
            if (phone.Length is < 10 or > 15) errors["phone"] = "Enter a valid mobile number.";
            if (altPhone.Length > 0 && altPhone.Length is < 10 or > 15) errors["alternatePhone"] = "Enter a valid phone number.";
            if (pin.Length > 0 && pin.Length is < 4 or > 10) errors["pinCode"] = "Enter a valid PIN code.";
            if (!string.IsNullOrWhiteSpace(dto.GstNumber) && dto.GstNumber.Trim().Length != 15)
                errors["gstNumber"] = "A GST number has 15 characters.";
            if (!string.IsNullOrWhiteSpace(dto.Website) &&
                !(Uri.TryCreate(dto.Website.Trim(), UriKind.Absolute, out var site) && (site.Scheme == Uri.UriSchemeHttps || site.Scheme == Uri.UriSchemeHttp)))
                errors["website"] = "Enter the full website address, starting with https://";
            if (code != null && !CodePattern.IsMatch(code))
                errors["organizationCode"] = "Use 2 to 30 letters, numbers or dashes.";
            if (!TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _))
                errors["timeZone"] = "Choose a valid time zone.";
            if (!CurrencyPattern.IsMatch(currency))
                errors["currency"] = "Use a 3-letter currency code such as INR.";
            if ((dto.Description?.Trim().Length ?? 0) > 1000)
                errors["description"] = "Keep the description under 1000 characters.";

            if (errors.Count > 0)
                throw new OrganizationLifecycleException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            if (await _context.Organizations.AnyAsync(o => o.Email == email && o.OrganizationId != (existingId ?? 0), ct))
                throw new OrganizationLifecycleException(409, "EMAIL_IN_USE", "An institute is already registered with this email.",
                    new() { ["email"] = "An institute is already registered with this email." });
            if (code != null && await _context.Organizations.AnyAsync(o => o.OrganizationCode == code && o.OrganizationId != (existingId ?? 0), ct))
                throw new OrganizationLifecycleException(409, "CODE_IN_USE", "Another organization already uses this code.",
                    new() { ["organizationCode"] = "Another organization already uses this code." });

            return new ProfileValues(
                name, owner, email, phone,
                Clean(dto.Website, 300) ?? string.Empty,
                string.IsNullOrWhiteSpace(dto.GstNumber) ? null : dto.GstNumber.Trim().ToUpperInvariant(),
                Clean(dto.City, 100), Clean(dto.State, 100), Clean(dto.Address, 500),
                Clean(dto.Industry, 100) ?? "Technical Training", Clean(dto.Country, 100) ?? "India",
                code, Clean(dto.OrganizationType, 60), Clean(dto.Description, 1000),
                altPhone.Length > 0 ? altPhone : null, pin.Length > 0 ? pin : null,
                timeZone, currency);
        }

        // ================= Edit and archive =================

        public async Task<OrganizationProfileDto> UpdateAsync(int organizationId, OrganizationUpdateDto dto, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            if (organization.Status == OrganizationStatus.Archived)
                throw new OrganizationLifecycleException(409, "ORGANIZATION_ARCHIVED", "Restore this organization before editing it.");

            var profile = await ValidateProfileAsync(dto, organizationId, ct);
            var before = Snapshot(organization);
            profile.ApplyTo(organization);
            var changed = Snapshot(organization).Where(kv => before[kv.Key] != kv.Value).Select(kv => kv.Key).ToList();
            if (changed.Count == 0)
                return OrganizationProfileDto.From(organization);

            // Field names only: values can be personal data and stay out of the audit trail.
            _audit.Add("Organization.Updated", superAdminId, null,
                $"{organization.OrganizationName}: changed {string.Join(", ", changed)}", "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            return OrganizationProfileDto.From(organization);
        }

        private static Dictionary<string, string?> Snapshot(Organization o) => new()
        {
            ["name"] = o.OrganizationName, ["owner"] = o.OwnerName, ["email"] = o.Email, ["phone"] = o.Phone,
            ["website"] = o.Website, ["gst"] = o.GstNumber, ["city"] = o.City, ["state"] = o.State,
            ["address"] = o.Address, ["industry"] = o.Industry, ["country"] = o.Country, ["code"] = o.OrganizationCode,
            ["type"] = o.OrganizationType, ["description"] = o.Description, ["alternatePhone"] = o.AlternatePhone,
            ["pinCode"] = o.PinCode, ["timeZone"] = o.TimeZone, ["currency"] = o.Currency,
        };

        public async Task<OrganizationProfileDto> ArchiveAsync(int organizationId, string reason, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            Require(organization, "archive", OrganizationStatus.Active, OrganizationStatus.Suspended, OrganizationStatus.Rejected);
            var why = RequireReason(reason);

            SetStatus(organization, OrganizationStatus.Archived, why);
            organization.ArchivedAt = UtcNow;
            organization.ActivationTokenHash = null;     // an unused activation link stops working
            organization.ActivationTokenExpiresAt = null;
            _audit.Add("Organization.Archived", superAdminId, null, $"{organization.OrganizationName}: {why}", "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            _guard.Invalidate(organizationId);

            await SendAsync(organization.Email, "Your Kini EduHub account is closed",
                $"<p>The Kini EduHub account of <strong>{H(organization.OrganizationName)}</strong> has been closed.</p>" +
                $"<p>Reason: {H(why)}</p><p>Your data is kept. Contact Kini EduHub support if you want it restored.</p>");
            return OrganizationProfileDto.From(organization);
        }

        // ================= List filters and sorting (also used by the export) =================

        private static IQueryable<Organization> Filter(IQueryable<Organization> query, OrganizationListQuery q)
        {
            if (!string.IsNullOrWhiteSpace(q.Status))
            {
                if (!Enum.TryParse<OrganizationStatus>(q.Status.Trim(), true, out var wanted) || !Enum.IsDefined(wanted))
                    throw new OrganizationLifecycleException(400, "INVALID_STATUS", "Unknown status filter.");
                query = query.Where(o => o.Status == wanted);
            }
            else
            {
                // Archived organizations only appear when asked for.
                query = query.Where(o => o.Status != OrganizationStatus.Archived);
            }

            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var term = q.Search.Trim();
                query = query.Where(o =>
                    o.OrganizationName.Contains(term) || o.Email.Contains(term) || o.Phone.Contains(term) ||
                    (o.OrganizationCode != null && o.OrganizationCode.Contains(term)) ||
                    (o.OwnerName != null && o.OwnerName.Contains(term)) || (o.City != null && o.City.Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(q.Type)) { var t = q.Type.Trim(); query = query.Where(o => o.OrganizationType == t); }
            if (!string.IsNullOrWhiteSpace(q.City)) { var c = q.City.Trim(); query = query.Where(o => o.City == c); }
            if (!string.IsNullOrWhiteSpace(q.State)) { var s = q.State.Trim(); query = query.Where(o => o.State == s); }
            if (!string.IsNullOrWhiteSpace(q.Plan))
            {
                var p = q.Plan.Trim();
                query = p.Equals("none", StringComparison.OrdinalIgnoreCase)
                    ? query.Where(o => !o.Subscriptions.Any())
                    : query.Where(o => o.Subscriptions.OrderByDescending(s => s.ExpiryDate).Select(s => s.PlanName).FirstOrDefault() == p);
            }
            if (q.CreatedFrom is { } from) { var f = from.Date; query = query.Where(o => o.CreatedDate >= f); }
            if (q.CreatedTo is { } to) { var t = to.Date.AddDays(1); query = query.Where(o => o.CreatedDate < t); }
            return query;
        }

        private static IQueryable<Organization> Sort(IQueryable<Organization> query, OrganizationListQuery q)
        {
            var desc = string.Equals(q.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
            IOrderedQueryable<Organization> ordered = (q.SortBy ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "name" => desc ? query.OrderByDescending(o => o.OrganizationName) : query.OrderBy(o => o.OrganizationName),
                "code" => desc ? query.OrderByDescending(o => o.OrganizationCode) : query.OrderBy(o => o.OrganizationCode),
                "createddate" => desc ? query.OrderByDescending(o => o.CreatedDate) : query.OrderBy(o => o.CreatedDate),
                "status" => desc ? query.OrderByDescending(o => o.Status) : query.OrderBy(o => o.Status),
                "city" => desc ? query.OrderByDescending(o => o.City) : query.OrderBy(o => o.City),
                "students" => desc ? query.OrderByDescending(o => o.Students.Count()) : query.OrderBy(o => o.Students.Count()),
                "courses" => desc ? query.OrderByDescending(o => o.Courses.Count()) : query.OrderBy(o => o.Courses.Count()),
                "planexpiresat" => desc
                    ? query.OrderByDescending(o => o.Subscriptions.Max(s => (DateTime?)s.ExpiryDate))
                    : query.OrderBy(o => o.Subscriptions.Max(s => (DateTime?)s.ExpiryDate)),
                "" => query.OrderBy(o => o.Status == OrganizationStatus.PendingApproval ? 0 : 1).ThenByDescending(o => o.CreatedDate),
                _ => throw new OrganizationLifecycleException(400, "INVALID_SORT", "Unknown sort column.")
            };
            return ordered.ThenByDescending(o => o.OrganizationId);   // stable paging
        }

        // ================= Details page =================

        public async Task<OrganizationStatisticsDto> GetStatisticsAsync(int organizationId, CancellationToken ct = default)
        {
            await EnsureExistsAsync(organizationId, ct);
            var id = organizationId;
            var plan = await _context.Subscriptions.AsNoTracking().Where(s => s.OrganizationId == id)
                .OrderByDescending(s => s.ExpiryDate).Select(s => new { s.PlanName, s.ExpiryDate, s.IsActive }).FirstOrDefaultAsync(ct);
            var key = id.ToString();

            return new OrganizationStatisticsDto
            {
                Branches = await _context.Branches.CountAsync(b => b.OrganizationId == id, ct),
                Departments = await _context.Departments.CountAsync(d => d.OrganizationId == id, ct),
                Students = await _context.Students.CountAsync(s => s.OrganizationId == id, ct),
                ActiveStudents = await _context.Students.CountAsync(s => s.OrganizationId == id && s.Status == "Active", ct),
                Mentors = await _context.Mentors.CountAsync(m => m.OrganizationId == id, ct),
                ActiveMentors = await _context.Mentors.CountAsync(m => m.OrganizationId == id && m.Status, ct),
                Employees = await _context.Employees.CountAsync(e => e.OrganizationId == id, ct),
                ActiveEmployees = await _context.Employees.CountAsync(e => e.OrganizationId == id && e.Status == "Active", ct),
                Courses = await _context.Courses.CountAsync(c => c.OrganizationId == id && !c.IsArchived, ct),
                PublicCourses = await _context.Courses.CountAsync(c => c.OrganizationId == id && !c.IsArchived && c.IsPublic, ct),
                Batches = await _context.Batches.CountAsync(b => b.OrganizationId == id, ct),
                ActiveBatches = await _context.Batches.CountAsync(b => b.OrganizationId == id && b.Status == BatchStatus.Active, ct),
                LiveClasses = await _context.LiveClasses.CountAsync(l => _context.Batches.Any(b => b.BatchId == l.BatchId && b.OrganizationId == id), ct),
                PlanName = plan?.PlanName,
                PlanExpiresAt = plan?.ExpiryDate,
                PlanActive = plan != null && plan.IsActive && plan.ExpiryDate > UtcNow,
                LastActivityAt = await _context.PlatformAuditLogs.AsNoTracking()
                    .Where(l => l.TargetType == "Organization" && l.TargetId == key)
                    .MaxAsync(l => (DateTime?)l.CreatedAt, ct)
            };
        }

        public static readonly string[] Tabs = { "branches", "students", "mentors", "employees", "courses", "batches" };

        public async Task<PagedResultDto<object>> GetTabAsync(int organizationId, string tab, string? search, int page, int pageSize, CancellationToken ct = default)
        {
            await EnsureExistsAsync(organizationId, ct);
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var id = organizationId;
            var term = search?.Trim();
            var has = !string.IsNullOrEmpty(term);

            // Each projection lists display fields only: no password hashes, tokens or Google subject ids.
            return (tab ?? string.Empty).ToLowerInvariant() switch
            {
                "branches" => await PageAsync(_context.Branches.AsNoTracking()
                    .Where(b => b.OrganizationId == id && (!has || b.BranchName.Contains(term!) || (b.Location != null && b.Location.Contains(term!))))
                    .OrderBy(b => b.BranchName).ThenBy(b => b.BranchId)
                    .Select(b => (object)new { b.BranchId, b.BranchName, b.Location, b.Status, b.CreatedDate }), page, pageSize, ct),
                "students" => await PageAsync(_context.Students.AsNoTracking()
                    .Where(s => s.OrganizationId == id && (!has || s.FirstName.Contains(term!) || s.LastName.Contains(term!) || s.Email.Contains(term!)))
                    .OrderBy(s => s.FirstName).ThenBy(s => s.StudentId)
                    .Select(s => (object)new
                    {
                        s.StudentId, Name = s.FirstName + " " + s.LastName, s.Email, s.Phone, s.Status,
                        CourseName = s.Course.CourseName, BatchName = s.Batch.BatchName, s.Attendance
                    }), page, pageSize, ct),
                "mentors" => await PageAsync(_context.Mentors.AsNoTracking()
                    .Where(m => m.OrganizationId == id && (!has || m.FirstName.Contains(term!) || m.LastName.Contains(term!) || m.Email.Contains(term!)))
                    .OrderBy(m => m.FirstName).ThenBy(m => m.MentorId)
                    .Select(m => (object)new
                    {
                        m.MentorId, Name = m.FirstName + " " + m.LastName, m.Email, m.Phone, Active = m.Status, m.CreatedDate,
                        Batches = m.Batches.Count()
                    }), page, pageSize, ct),
                "employees" => await PageAsync(_context.Employees.AsNoTracking()
                    .Where(e => e.OrganizationId == id && (!has || e.FirstName.Contains(term!) || e.LastName.Contains(term!) || e.Email.Contains(term!)))
                    .OrderBy(e => e.FirstName).ThenBy(e => e.EmployeeId)
                    .Select(e => (object)new { e.EmployeeId, Name = e.FirstName + " " + e.LastName, e.Email, e.Phone, e.Role, e.EmployeeType, e.Status }),
                    page, pageSize, ct),
                "courses" => await PageAsync(_context.Courses.AsNoTracking()
                    .Where(c => c.OrganizationId == id && (!has || c.CourseName.Contains(term!) || c.CourseCode.Contains(term!)))
                    .OrderBy(c => c.IsArchived).ThenBy(c => c.CourseName).ThenBy(c => c.CourseId)
                    .Select(c => (object)new
                    {
                        c.CourseId, c.CourseName, c.CourseCode, c.Level, c.Duration, c.Price, Active = c.Status, c.IsPublic, c.IsArchived,
                        Batches = c.Batches.Count(),
                        Students = _context.Students.Count(s => s.CourseId == c.CourseId)
                    }), page, pageSize, ct),
                "batches" => await PageAsync(_context.Batches.AsNoTracking()
                    .Where(b => b.OrganizationId == id && (!has || b.BatchName.Contains(term!)))
                    .OrderByDescending(b => b.StartDate).ThenBy(b => b.BatchId)
                    .Select(b => (object)new
                    {
                        b.BatchId, b.BatchName, CourseName = b.Course.CourseName, MentorName = b.Mentor.FirstName + " " + b.Mentor.LastName,
                        BatchType = b.BatchType.ToString(), Status = b.Status.ToString(), b.StartDate, b.EndDate, b.Capacity,
                        Students = b.Students.Count()
                    }), page, pageSize, ct),
                _ => throw new OrganizationLifecycleException(404, "UNKNOWN_TAB", "Unknown details tab.")
            };
        }

        public async Task<PagedResultDto<OrganizationActivityDto>> GetActivityAsync(int organizationId, int page, int pageSize, CancellationToken ct = default)
        {
            await EnsureExistsAsync(organizationId, ct);
            var key = organizationId.ToString();
            return await PageAsync(_context.PlatformAuditLogs.AsNoTracking()
                .Where(l => l.TargetType == "Organization" && l.TargetId == key)
                .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.PlatformAuditLogId)
                .Select(l => new OrganizationActivityDto
                {
                    Id = l.PlatformAuditLogId, Action = l.Action, ActorType = l.ActorType, ActorEmail = l.ActorEmail,
                    Details = l.Details, CreatedAt = l.CreatedAt
                }), Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
        }

        private static async Task<PagedResultDto<T>> PageAsync<T>(IQueryable<T> query, int page, int pageSize, CancellationToken ct) => new()
        {
            TotalRecords = await query.CountAsync(ct),
            Data = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct),
            Page = page,
            PageSize = pageSize
        };

        private async Task EnsureExistsAsync(int organizationId, CancellationToken ct)
        {
            if (!await _context.Organizations.AnyAsync(o => o.OrganizationId == organizationId, ct))
                throw NotFound();
        }

        // ================= CSV export =================

        public async Task<(string FileName, byte[] Content, int Rows)> ExportCsvAsync(OrganizationListQuery q, int superAdminId, CancellationToken ct = default)
        {
            var query = Sort(Filter(_context.Organizations.AsNoTracking(), q), q);
            var total = await query.CountAsync(ct);
            if (total > MaxExportRows)
                throw new OrganizationLifecycleException(400, "EXPORT_TOO_LARGE",
                    $"This export has {total} organizations. Narrow the filters to {MaxExportRows} or fewer.");

            var rows = await Project(query).ToListAsync(ct);
            var csv = new StringBuilder();
            csv.AppendLine(string.Join(",", new[]
            {
                "Code", "Organization", "Type", "Owner", "Email", "Phone", "City", "State", "Country", "Status",
                "Students", "Mentors", "Employees", "Courses", "Batches", "Plan", "Plan expires", "Owner activated", "Created"
            }.Select(Csv)));
            foreach (var o in rows)
            {
                csv.AppendLine(string.Join(",", new[]
                {
                    o.OrganizationCode, o.OrganizationName, o.OrganizationType, o.OwnerName, o.Email, o.Phone, o.City, o.State, o.Country,
                    o.Status, I(o.Students), I(o.Mentors), I(o.Employees), I(o.Courses), I(o.Batches), o.PlanName,
                    o.PlanExpiresAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), o.OwnerActivated ? "Yes" : "No",
                    o.CreatedDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                }.Select(Csv)));
            }

            var filters = string.Join(", ", new[]
            {
                q.Status is { Length: > 0 } ? $"status={q.Status}" : null,
                q.Search is { Length: > 0 } ? "search" : null,   // the search text itself may be personal data
                q.Type is { Length: > 0 } ? $"type={q.Type}" : null,
                q.City is { Length: > 0 } ? $"city={q.City}" : null,
                q.State is { Length: > 0 } ? $"state={q.State}" : null,
                q.Plan is { Length: > 0 } ? $"plan={q.Plan}" : null,
                q.CreatedFrom is { } f ? $"from={f:yyyy-MM-dd}" : null,
                q.CreatedTo is { } t ? $"to={t:yyyy-MM-dd}" : null,
            }.Where(x => x != null));
            _audit.Add("Organization.Exported", superAdminId, null,
                $"{rows.Count} organizations exported{(filters.Length > 0 ? $" ({filters})" : string.Empty)}", "Organization", null);
            await _context.SaveChangesAsync(ct);

            // UTF-8 with BOM so Excel shows non-ASCII names correctly.
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            return ($"organizations-{UtcNow:yyyyMMdd-HHmm}.csv", bytes, rows.Count);
        }

        private static string I(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Quotes a CSV cell and neutralises spreadsheet formulas: a value starting with
        /// = + - @ tab or carriage return is prefixed with an apostrophe so Excel and
        /// Sheets show it as text instead of running it.
        /// </summary>
        public static string Csv(string? value)
        {
            var v = value ?? string.Empty;
            if (v.Length > 0 && "=+-@\t\r".Contains(v[0]))
                v = "'" + v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }

        // ================= Logo (Super Admin) =================

        private string LogoFolder => Path.Combine(
            _environment?.WebRootPath ?? Path.Combine(_environment?.ContentRootPath ?? AppContext.BaseDirectory, "wwwroot"),
            "uploads", "organization-logos");

        public async Task<string> SetLogoAsync(int organizationId, IFormFile? file, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            if (file == null || file.Length == 0)
                throw new OrganizationLifecycleException(400, "LOGO_REQUIRED", "Please choose a logo image.");
            if (file.Length > OrganizationLogoService.MaxBytes)
                throw new OrganizationLifecycleException(400, "LOGO_TOO_LARGE", "Logo must be 2 MB or smaller.");

            byte[] bytes;
            await using (var input = file.OpenReadStream())
            using (var buffer = new MemoryStream((int)file.Length))
            {
                await input.CopyToAsync(buffer, ct);
                bytes = buffer.ToArray();
            }

            // The file's real content decides the type; SVG is refused because it can carry script.
            var type = PrivateFileStorage.DetectImageType(bytes)
                ?? throw new OrganizationLifecycleException(400, "LOGO_TYPE", "Only PNG, JPG, JPEG or WebP images are allowed.");

            Directory.CreateDirectory(LogoFolder);
            var fileName = $"{organization.OrganizationId}_{Guid.NewGuid():N}{type.Extension}";
            await File.WriteAllBytesAsync(Path.Combine(LogoFolder, fileName), bytes, ct);

            var oldUrl = organization.LogoUrl;
            organization.LogoUrl = LogoUrlPrefix + fileName;
            _audit.Add("Organization.LogoChanged", superAdminId, null, organization.OrganizationName, "Organization", organizationId.ToString());
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch
            {
                TryDeleteLogo(LogoUrlPrefix + fileName);
                throw;
            }
            if (!string.IsNullOrWhiteSpace(oldUrl) && oldUrl != organization.LogoUrl)
                TryDeleteLogo(oldUrl);
            return organization.LogoUrl;
        }

        public async Task RemoveLogoAsync(int organizationId, int superAdminId, CancellationToken ct = default)
        {
            var organization = await LoadAsync(organizationId, ct);
            if (string.IsNullOrWhiteSpace(organization.LogoUrl))
                return;
            var oldUrl = organization.LogoUrl;
            organization.LogoUrl = null;
            _audit.Add("Organization.LogoRemoved", superAdminId, null, organization.OrganizationName, "Organization", organizationId.ToString());
            await _context.SaveChangesAsync(ct);
            TryDeleteLogo(oldUrl);
        }

        // Deletes a file only when the URL points directly inside the logos folder.
        private void TryDeleteLogo(string? url)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(url) || !url.StartsWith(LogoUrlPrefix, StringComparison.Ordinal))
                    return;
                var name = url[LogoUrlPrefix.Length..];
                if (name.Length == 0 || name != Path.GetFileName(name))
                    return;
                var path = Path.Combine(LogoFolder, name);
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not delete old organization logo file");
            }
        }
    }
}
