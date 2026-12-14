using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Access
{
    public class PlatformRoleDto
    {
        public int RoleId { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsSystem { get; set; }
        public bool IsActive { get; set; }
        public bool Editable { get; set; }
        public int Users { get; set; }
        public List<string> Permissions { get; set; } = new();
    }

    public class PlatformRoleInputDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public List<string>? Permissions { get; set; }
    }

    public class PlatformPermissionDto
    {
        public string Code { get; set; } = string.Empty;
        public string Module { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
    }

    public class PlatformUserDto
    {
        public int SuperAdminId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public bool IsActive { get; set; }
        public bool MfaEnabled { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public DateTime? CreatedAt { get; set; }
        public List<string> Roles { get; set; } = new();
        public bool IsMe { get; set; }
    }

    public class PlatformUserInputDto
    {
        public string Email { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public List<string> Roles { get; set; } = new();
    }

    public class PlatformUserRolesInputDto
    {
        public List<string> Roles { get; set; } = new();
        public string? Reason { get; set; }
    }

    public class MyPlatformAccessDto
    {
        public int SuperAdminId { get; set; }
        public List<string> Roles { get; set; } = new();
        public List<string> Permissions { get; set; } = new();
    }

    /// <summary>
    /// Platform roles, permissions and users. Guard rails:
    /// - Nobody grants a permission they don't hold (escalation attempts are refused and audited).
    /// - SUPER_ADMIN is a system role: its permissions can't be changed and only a Super Admin assigns it.
    /// - The last active Super Admin can't be deactivated or lose SUPER_ADMIN.
    /// - System roles can't be deleted (there is no delete; roles are deactivated).
    /// </summary>
    public class PlatformRoleService
    {
        private static readonly Regex CodeChars = new("[^A-Z0-9]+", RegexOptions.Compiled);
        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger _audit;
        private readonly IPlatformPermissionService _permissions;
        private readonly TimeProvider _clock;

        public PlatformRoleService(ApplicationDbContext db, IPlatformAuditLogger audit, IPlatformPermissionService permissions, TimeProvider? clock = null)
        {
            _db = db;
            _audit = audit;
            _permissions = permissions;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public async Task<MyPlatformAccessDto> MeAsync(int me, CancellationToken ct = default)
        {
            var a = await _permissions.GetAsync(me, ct);
            return new MyPlatformAccessDto { SuperAdminId = me, Roles = a.Roles.ToList(), Permissions = a.IsActive ? a.Permissions.OrderBy(p => p).ToList() : new() };
        }

        public async Task<List<PlatformPermissionDto>> PermissionCatalogAsync(CancellationToken ct = default) =>
            await _db.PlatformPermissions.AsNoTracking().OrderBy(p => p.Module).ThenBy(p => p.PermissionId)
                .Select(p => new PlatformPermissionDto { Code = p.Code, Module = p.Module, Action = p.Action }).ToListAsync(ct);

        public async Task<List<PlatformRoleDto>> RolesAsync(CancellationToken ct = default)
        {
            var roles = await _db.PlatformRoles.AsNoTracking().OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name).ToListAsync(ct);
            var perms = await _db.PlatformRolePermissions.AsNoTracking().Select(rp => new { rp.RoleId, rp.Permission!.Code }).ToListAsync(ct);
            var all = await _db.PlatformPermissions.AsNoTracking().Select(p => p.Code).ToListAsync(ct);
            var users = await _db.PlatformUserRoles.AsNoTracking().GroupBy(u => u.RoleId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
            return roles.Select(r => new PlatformRoleDto
            {
                RoleId = r.RoleId, Code = r.Code, Name = r.Name, Description = r.Description, IsSystem = r.IsSystem, IsActive = r.IsActive,
                Editable = r.Code != PlatformRole.SuperAdminCode,
                Users = users.FirstOrDefault(u => u.Key == r.RoleId)?.Count ?? 0,
                Permissions = r.Code == PlatformRole.SuperAdminCode ? all : perms.Where(p => p.RoleId == r.RoleId).Select(p => p.Code).OrderBy(c => c).ToList(),
            }).ToList();
        }

        public async Task<PlatformRoleDto> CreateRoleAsync(PlatformRoleInputDto dto, int me, CancellationToken ct = default)
        {
            var name = (dto.Name ?? string.Empty).Trim();
            if (name.Length is < 3 or > 100) throw BillingException.Invalid("name", "Enter a role name (3–100 characters).");
            var code = "CUSTOM_" + CodeChars.Replace(name.ToUpperInvariant(), "_").Trim('_');
            if (code.Length > 40) code = code[..40];
            if (await _db.PlatformRoles.AnyAsync(r => r.Code == code || r.Name == name, ct))
                throw new BillingException(409, "ROLE_EXISTS", "A role with this name already exists.", new() { ["name"] = "A role with this name already exists." });

            var role = new PlatformRole { Code = code, Name = name, Description = Trim(dto.Description, 500), IsActive = dto.IsActive, CreatedAt = Now, UpdatedAt = Now };
            _db.PlatformRoles.Add(role);
            await _db.SaveChangesAsync(ct);
            _audit.Add("Role.Created", me, null, $"{name} ({code})", "PlatformRole", role.RoleId.ToString());
            await SetPermissionsCoreAsync(role, dto.Permissions ?? new(), me, ct);
            return (await RolesAsync(ct)).First(r => r.RoleId == role.RoleId);
        }

        public async Task<PlatformRoleDto> UpdateRoleAsync(int roleId, PlatformRoleInputDto dto, int me, CancellationToken ct = default)
        {
            var role = await _db.PlatformRoles.FirstOrDefaultAsync(r => r.RoleId == roleId, ct) ?? throw BillingException.NotFound("Role");
            if (role.Code == PlatformRole.SuperAdminCode)
                throw new BillingException(409, "SYSTEM_ROLE", "The Super Admin role can't be changed.");
            var name = (dto.Name ?? string.Empty).Trim();
            if (name.Length is < 3 or > 100) throw BillingException.Invalid("name", "Enter a role name (3–100 characters).");
            if (await _db.PlatformRoles.AnyAsync(r => r.Name == name && r.RoleId != roleId, ct))
                throw new BillingException(409, "ROLE_EXISTS", "A role with this name already exists.", new() { ["name"] = "A role with this name already exists." });
            var changes = new List<string>();
            if (role.Name != name) changes.Add($"name {role.Name} → {name}");
            if (role.IsActive != dto.IsActive) changes.Add(dto.IsActive ? "activated" : "deactivated");
            role.Name = name;
            role.Description = Trim(dto.Description, 500);
            role.IsActive = dto.IsActive;
            role.UpdatedAt = Now;
            role.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            if (changes.Count > 0) _audit.Add("Role.Updated", me, null, $"{role.Code}: {string.Join(", ", changes)}", "PlatformRole", roleId.ToString());
            await SaveAsync(ct);
            if (dto.Permissions != null) await SetPermissionsCoreAsync(role, dto.Permissions, me, ct);
            _permissions.InvalidateAll();
            return (await RolesAsync(ct)).First(r => r.RoleId == roleId);
        }

        public async Task<PlatformRoleDto> SetPermissionsAsync(int roleId, List<string> permissions, int me, CancellationToken ct = default)
        {
            var role = await _db.PlatformRoles.FirstOrDefaultAsync(r => r.RoleId == roleId, ct) ?? throw BillingException.NotFound("Role");
            if (role.Code == PlatformRole.SuperAdminCode)
                throw new BillingException(409, "SYSTEM_ROLE", "The Super Admin role always has every permission.");
            await SetPermissionsCoreAsync(role, permissions, me, ct);
            return (await RolesAsync(ct)).First(r => r.RoleId == roleId);
        }

        private async Task SetPermissionsCoreAsync(PlatformRole role, List<string> requested, int me, CancellationToken ct)
        {
            var wanted = requested.Select(p => p.Trim().ToLowerInvariant()).Where(p => p.Length > 0).ToHashSet();
            var catalog = await _db.PlatformPermissions.ToDictionaryAsync(p => p.Code, ct);
            var unknown = wanted.Where(w => !catalog.ContainsKey(w)).ToList();
            if (unknown.Count > 0) throw BillingException.Invalid("permissions", $"Unknown permissions: {string.Join(", ", unknown)}.");

            var current = await _db.PlatformRolePermissions.Where(rp => rp.RoleId == role.RoleId).Include(rp => rp.Permission).ToListAsync(ct);
            var currentCodes = current.Select(c => c.Permission!.Code).ToHashSet();
            var adding = wanted.Except(currentCodes).ToList();
            var removing = current.Where(c => !wanted.Contains(c.Permission!.Code)).ToList();
            if (adding.Count == 0 && removing.Count == 0) return;

            // No escalation: you can only grant or remove permissions you hold yourself.
            var mine = await PlatformPermissionService.LoadAsync(_db, me, ct);
            var beyond = adding.Concat(removing.Select(r => r.Permission!.Code)).Where(p => !mine.Has(p)).ToList();
            if (beyond.Count > 0)
            {
                _audit.Add("PrivilegeEscalation.Blocked", me, null, $"Tried to change {string.Join(", ", beyond)} on {role.Code} without holding them", "PlatformRole", role.RoleId.ToString());
                await _db.SaveChangesAsync(ct);
                throw new BillingException(403, "ESCALATION_BLOCKED", $"You can't grant or remove permissions you don't have: {string.Join(", ", beyond)}.");
            }

            _db.PlatformRolePermissions.RemoveRange(removing);
            foreach (var code in adding) _db.PlatformRolePermissions.Add(new PlatformRolePermission { RoleId = role.RoleId, PermissionId = catalog[code].PermissionId });
            if (adding.Count > 0) _audit.Add("Role.PermissionsGranted", me, null, $"{role.Code}: +{string.Join(", ", adding)}", "PlatformRole", role.RoleId.ToString());
            if (removing.Count > 0) _audit.Add("Role.PermissionsRemoved", me, null, $"{role.Code}: −{string.Join(", ", removing.Select(r => r.Permission!.Code))}", "PlatformRole", role.RoleId.ToString());
            await _db.SaveChangesAsync(ct);
            _permissions.InvalidateAll();
        }

        // ---------------- Platform users ----------------

        public async Task<List<PlatformUserDto>> UsersAsync(int me, CancellationToken ct = default)
        {
            var roles = await _db.PlatformUserRoles.AsNoTracking().Select(r => new { r.SuperAdminId, r.Role!.Code }).ToListAsync(ct);
            return (await _db.SuperAdmins.AsNoTracking().OrderBy(a => a.Email).ToListAsync(ct)).Select(a => new PlatformUserDto
            {
                SuperAdminId = a.SuperAdminId, Email = a.Email, FullName = a.FullName, IsActive = a.IsActive, MfaEnabled = a.MfaEnabled,
                LastLoginAt = a.LastLoginAt, CreatedAt = a.CreatedAt, IsMe = a.SuperAdminId == me,
                Roles = roles.Where(r => r.SuperAdminId == a.SuperAdminId).Select(r => r.Code).OrderBy(c => c).ToList(),
            }).ToList();
        }

        /// <summary>
        /// Creates a platform user with an unusable random password. They set their own password with
        /// "Forgot password" on the Super Admin sign-in page, then set up two-step verification.
        /// </summary>
        public async Task<PlatformUserDto> CreateUserAsync(PlatformUserInputDto dto, int me, CancellationToken ct = default)
        {
            var email = (dto.Email ?? string.Empty).Trim().ToLowerInvariant();
            try { if (new MailAddress(email).Address != email) throw new FormatException(); }
            catch (FormatException) { throw BillingException.Invalid("email", "Enter a valid email address."); }
            if (await _db.SuperAdmins.AnyAsync(a => a.Email == email, ct))
                throw new BillingException(409, "EMAIL_IN_USE", "A platform user with this email already exists.", new() { ["email"] = "A platform user with this email already exists." });
            if (dto.Roles == null || dto.Roles.Count == 0) throw BillingException.Invalid("roles", "Choose at least one role.");

            var user = new SuperAdmin
            {
                Email = email, FullName = Trim(dto.FullName, 150), IsActive = true, CreatedAt = Now,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))),
            };
            _db.SuperAdmins.Add(user);
            await _db.SaveChangesAsync(ct);
            _audit.Add("PlatformUser.Created", me, null, $"{email}", "SuperAdmin", user.SuperAdminId.ToString());
            await SetUserRolesCoreAsync(user.SuperAdminId, dto.Roles, "Initial roles", me, ct);
            return (await UsersAsync(me, ct)).First(u => u.SuperAdminId == user.SuperAdminId);
        }

        public async Task<PlatformUserDto> SetUserRolesAsync(int userId, PlatformUserRolesInputDto dto, int me, CancellationToken ct = default)
        {
            await SetUserRolesCoreAsync(userId, dto.Roles ?? new(), dto.Reason, me, ct);
            return (await UsersAsync(me, ct)).First(u => u.SuperAdminId == userId);
        }

        private async Task SetUserRolesCoreAsync(int userId, List<string> roleCodes, string? reason, int me, CancellationToken ct)
        {
            var user = await _db.SuperAdmins.FirstOrDefaultAsync(a => a.SuperAdminId == userId, ct) ?? throw BillingException.NotFound("Platform user");
            var wanted = roleCodes.Select(c => c.Trim().ToUpperInvariant()).ToHashSet();
            var roles = await _db.PlatformRoles.Where(r => wanted.Contains(r.Code)).ToListAsync(ct);
            if (roles.Count != wanted.Count) throw BillingException.Invalid("roles", "Unknown role.");
            var current = await _db.PlatformUserRoles.Include(r => r.Role).Where(r => r.SuperAdminId == userId).ToListAsync(ct);
            var adding = roles.Where(r => current.All(c => c.RoleId != r.RoleId)).ToList();
            var removing = current.Where(c => !wanted.Contains(c.Role!.Code)).ToList();
            if (adding.Count == 0 && removing.Count == 0) return;

            var mine = await PlatformPermissionService.LoadAsync(_db, me, ct);
            // SUPER_ADMIN is assigned or removed only by a Super Admin; any other role only by someone holding all of its permissions.
            foreach (var role in adding.Concat(removing.Select(r => r.Role!)))
            {
                var needed = role.Code == PlatformRole.SuperAdminCode
                    ? null
                    : await _db.PlatformRolePermissions.Where(rp => rp.RoleId == role.RoleId).Select(rp => rp.Permission!.Code).ToListAsync(ct);
                var allowed = role.Code == PlatformRole.SuperAdminCode ? mine.IsSuperAdmin : needed!.All(mine.Has);
                if (!allowed)
                {
                    _audit.Add("PrivilegeEscalation.Blocked", me, null, $"Tried to change role {role.Code} of {user.Email}", "SuperAdmin", userId.ToString());
                    await _db.SaveChangesAsync(ct);
                    throw new BillingException(403, "ESCALATION_BLOCKED", $"You can't assign or remove the {role.Name} role.");
                }
            }
            if (removing.Any(r => r.Role!.Code == PlatformRole.SuperAdminCode))
                await EnsureAnotherSuperAdminAsync(userId, ct);

            _db.PlatformUserRoles.RemoveRange(removing);
            foreach (var r in adding) _db.PlatformUserRoles.Add(new PlatformUserRole { SuperAdminId = userId, RoleId = r.RoleId, AssignedAt = Now, AssignedBy = me });
            _audit.Add("PlatformUser.RolesChanged", me, null,
                $"{user.Email}: +{string.Join(", ", adding.Select(a => a.Code))} −{string.Join(", ", removing.Select(r => r.Role!.Code))}{(string.IsNullOrWhiteSpace(reason) ? "" : $". {reason!.Trim()}")}",
                "SuperAdmin", userId.ToString());
            await _db.SaveChangesAsync(ct);
            _permissions.Invalidate(userId);
        }

        public async Task<PlatformUserDto> SetUserActiveAsync(int userId, bool active, int me, CancellationToken ct = default)
        {
            var user = await _db.SuperAdmins.FirstOrDefaultAsync(a => a.SuperAdminId == userId, ct) ?? throw BillingException.NotFound("Platform user");
            if (user.IsActive == active) return (await UsersAsync(me, ct)).First(u => u.SuperAdminId == userId);
            if (!active)
            {
                if (userId == me) throw new BillingException(409, "SELF_DEACTIVATION", "You can't deactivate your own account.");
                var target = await PlatformPermissionService.LoadAsync(_db, userId, ct);
                var mine = await PlatformPermissionService.LoadAsync(_db, me, ct);
                if (target.IsSuperAdmin)
                {
                    if (!mine.IsSuperAdmin) throw new BillingException(403, "ESCALATION_BLOCKED", "Only a Super Admin can deactivate a Super Admin.");
                    await EnsureAnotherSuperAdminAsync(userId, ct);
                }
            }
            user.IsActive = active;
            _audit.Add(active ? "PlatformUser.Activated" : "PlatformUser.Deactivated", me, null, user.Email, "SuperAdmin", userId.ToString());
            await _db.SaveChangesAsync(ct);
            _permissions.Invalidate(userId);
            return (await UsersAsync(me, ct)).First(u => u.SuperAdminId == userId);
        }

        /// <summary>The platform must always keep at least one active Super Admin.</summary>
        private async Task EnsureAnotherSuperAdminAsync(int excludingUserId, CancellationToken ct)
        {
            var others = await _db.PlatformUserRoles.CountAsync(r => r.Role!.Code == PlatformRole.SuperAdminCode && r.Role.IsActive
                && r.SuperAdminId != excludingUserId && r.SuperAdmin!.IsActive, ct);
            if (others == 0)
                throw new BillingException(409, "LAST_SUPER_ADMIN", "This is the last active Super Admin. Make someone else a Super Admin first.");
        }

        private async Task SaveAsync(CancellationToken ct)
        {
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { throw new BillingException(409, "CONCURRENT_UPDATE", "This role was changed by someone else. Reload and try again."); }
        }

        private static string? Trim(string? s, int max)
        {
            var t = s?.Trim();
            return string.IsNullOrEmpty(t) ? null : t.Length > max ? t[..max] : t;
        }
    }
}
