using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models.StaffAttendance;

namespace TalentSphereAPI.Services.StaffAttendance
{
    public class StaffDeviceDto
    {
        public int StaffDeviceId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string? Role { get; set; }
        public string? Label { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime RegisteredAtUtc { get; set; }
        public string? DecidedBy { get; set; }
        public DateTime? DecidedAtUtc { get; set; }
        public DateTime? LastSeenAtUtc { get; set; }
    }

    public class StaffDeviceListDto
    {
        public List<StaffDeviceDto> Items { get; set; } = new();
        public int Pending { get; set; }
        public int Approved { get; set; }
        public int Revoked { get; set; }
        public bool RequireApprovedDevice { get; set; }
    }

    public interface IStaffDeviceAdminService
    {
        Task<StaffDeviceListDto> ListAsync(OrganizationActor actor, string? status, CancellationToken ct = default);
        Task<StaffDeviceDto> ApproveAsync(OrganizationActor actor, int staffDeviceId, CancellationToken ct = default);
        Task<StaffDeviceDto> RevokeAsync(OrganizationActor actor, int staffDeviceId, CancellationToken ct = default);
    }

    /// <summary>D8: HR approves or revokes staff devices. A revoke applies to the next check-in or check-out.</summary>
    public class StaffDeviceAdminService : IStaffDeviceAdminService
    {
        private readonly ApplicationDbContext _db;
        private readonly IStaffSecuritySettingsProvider _settings;

        public StaffDeviceAdminService(ApplicationDbContext db, IStaffSecuritySettingsProvider settings)
        {
            _db = db;
            _settings = settings;
        }

        public async Task<StaffDeviceListDto> ListAsync(OrganizationActor actor, string? status, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var filter = Canonical(status);
            if (status != null && status.Length > 0 && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase) && filter == null)
                throw StaffAttendanceException.Invalid("INVALID_STATUS", "Choose Pending, Approved, Revoked or All.");

            var counts = await _db.StaffDevices.AsNoTracking().Where(d => d.OrganizationId == org)
                .GroupBy(d => d.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            var q = _db.StaffDevices.AsNoTracking().Where(d => d.OrganizationId == org);
            if (filter != null) q = q.Where(d => d.Status == filter);
            var rows = await q.OrderBy(d => d.Status == StaffDeviceStatuses.Pending ? 0 : d.Status == StaffDeviceStatuses.Approved ? 1 : 2)
                .ThenByDescending(d => d.RegisteredAtUtc).Take(500).ToListAsync(ct);

            return new StaffDeviceListDto
            {
                Items = await MapAsync(org, rows, ct),
                Pending = counts.FirstOrDefault(c => c.Key == StaffDeviceStatuses.Pending)?.Count ?? 0,
                Approved = counts.FirstOrDefault(c => c.Key == StaffDeviceStatuses.Approved)?.Count ?? 0,
                Revoked = counts.FirstOrDefault(c => c.Key == StaffDeviceStatuses.Revoked)?.Count ?? 0,
                RequireApprovedDevice = (await _settings.GetAsync(org, ct)).RequireApprovedDevice,
            };
        }

        public Task<StaffDeviceDto> ApproveAsync(OrganizationActor actor, int staffDeviceId, CancellationToken ct = default) =>
            DecideAsync(actor, staffDeviceId, StaffDeviceStatuses.Approved, ct);

        public Task<StaffDeviceDto> RevokeAsync(OrganizationActor actor, int staffDeviceId, CancellationToken ct = default) =>
            DecideAsync(actor, staffDeviceId, StaffDeviceStatuses.Revoked, ct);

        private async Task<StaffDeviceDto> DecideAsync(OrganizationActor actor, int staffDeviceId, string status, CancellationToken ct)
        {
            var device = await _db.StaffDevices.FirstOrDefaultAsync(d => d.StaffDeviceId == staffDeviceId && d.OrganizationId == actor.OrganizationId, ct)
                ?? throw StaffAttendanceException.NotFound("The device");
            if (device.Status == status)
                throw StaffAttendanceException.Conflict("DEVICE_UNCHANGED", status == StaffDeviceStatuses.Approved ? "This device is already approved." : "This device is already revoked.");

            if (status == StaffDeviceStatuses.Approved)
            {
                var owner = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == device.EmployeeId)
                    .Select(e => new { e.Status, e.UserId }).FirstOrDefaultAsync(ct);
                // Nobody approves their own device: HR's own devices are approved by another HR user or the institute admin.
                if (!actor.IsOrganizationAdmin && actor.UserId != null && owner?.UserId == actor.UserId)
                    throw StaffAttendanceException.Forbidden("You cannot approve your own device. Ask another HR user or the institute admin.");
                var left = owner?.Status;
                if (TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(left))
                    throw StaffAttendanceException.Invalid("EMPLOYEE_NOT_ACTIVE", "This staff member is no longer active, so their device cannot be approved.");
            }

            device.Status = status;
            device.DecidedBy = actor.Actor;
            device.DecidedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return (await MapAsync(actor.OrganizationId, new List<StaffDevice> { device }, ct))[0];
        }

        private static string? Canonical(string? status) =>
            string.Equals(status, StaffDeviceStatuses.Pending, StringComparison.OrdinalIgnoreCase) ? StaffDeviceStatuses.Pending
            : string.Equals(status, StaffDeviceStatuses.Approved, StringComparison.OrdinalIgnoreCase) ? StaffDeviceStatuses.Approved
            : string.Equals(status, StaffDeviceStatuses.Revoked, StringComparison.OrdinalIgnoreCase) ? StaffDeviceStatuses.Revoked
            : null;

        private async Task<List<StaffDeviceDto>> MapAsync(int org, List<StaffDevice> rows, CancellationToken ct)
        {
            var employeeIds = rows.Select(r => r.EmployeeId).Distinct().ToList();
            var employees = await _db.Employees.AsNoTracking().Where(e => e.OrganizationId == org && employeeIds.Contains(e.EmployeeId))
                .Select(e => new { e.EmployeeId, e.FirstName, e.LastName, e.Role }).ToDictionaryAsync(e => e.EmployeeId, ct);

            var userIds = rows.Select(r => r.DecidedBy).Where(a => a != null && a.StartsWith("User:"))
                .Select(a => int.TryParse(a![5..], out var id) ? id : 0).Where(id => id > 0).Distinct().ToList();
            var users = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName }).ToDictionaryAsync(u => u.UserId, ct);
            string? Name(string? actor) =>
                actor == null ? null
                : actor.StartsWith("OrganizationAdmin:") ? "Institute admin"
                : actor.StartsWith("User:") && int.TryParse(actor[5..], out var id) && users.TryGetValue(id, out var u) ? $"{u.FirstName} {u.LastName}".Trim()
                : actor;

            return rows.Select(r => new StaffDeviceDto
            {
                StaffDeviceId = r.StaffDeviceId,
                EmployeeId = r.EmployeeId,
                EmployeeName = employees.TryGetValue(r.EmployeeId, out var e) ? $"{e.FirstName} {e.LastName}".Trim() : $"Employee {r.EmployeeId}",
                Role = employees.TryGetValue(r.EmployeeId, out var e2) ? e2.Role?.ToString() : null,
                Label = r.Label,
                Status = r.Status,
                RegisteredAtUtc = r.RegisteredAtUtc,
                DecidedBy = Name(r.DecidedBy),
                DecidedAtUtc = r.DecidedAtUtc,
                LastSeenAtUtc = r.LastSeenAtUtc,
            }).ToList();
        }
    }
}
