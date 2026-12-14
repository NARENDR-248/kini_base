using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Services.Operations
{
    /// <summary>One event to tell people about. DedupKey makes the same event notify each recipient once.</summary>
    public sealed record PlatformEvent(NotificationType Type, string Title, string Message, string? Link,
        ReferenceType ReferenceType, int ReferenceId, string DedupKey);

    public interface IPlatformNotifier
    {
        /// <summary>Platform staff who hold <paramref name="permission"/> (or only <paramref name="onlyIds"/> among them).</summary>
        Task NotifyStaffAsync(PlatformEvent e, string permission, IEnumerable<int>? onlyIds = null, CancellationToken ct = default);

        /// <summary>The organization admin (in-app on the organization bell) and, optionally, an email address.</summary>
        Task NotifyOrganizationAsync(int organizationId, PlatformEvent e, string? emailTo = null, CancellationToken ct = default);
    }

    /// <summary>
    /// Adds in-app notifications (existing Notifications table) and queued emails (PlatformEmailOutbox)
    /// to the caller's DbContext; the caller's SaveChanges stores them together with its own change.
    /// Respects global notification settings and per-recipient preferences. Never logs message bodies.
    /// </summary>
    public class PlatformNotifier : IPlatformNotifier
    {
        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _clock;
        private readonly string _frontendBase;

        public PlatformNotifier(ApplicationDbContext db, IOptions<PublicEnrollmentOptions>? options = null, TimeProvider? clock = null)
        {
            _db = db;
            _clock = clock ?? TimeProvider.System;
            _frontendBase = (options?.Value.FrontendBaseUrl ?? string.Empty).TrimEnd('/');
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        public async Task NotifyStaffAsync(PlatformEvent e, string permission, IEnumerable<int>? onlyIds = null, CancellationToken ct = default)
        {
            var settings = await SettingsAsync(ct);
            var ids = await _db.SuperAdmins.AsNoTracking().Where(s => s.IsActive).Select(s => new { s.SuperAdminId, s.Email }).ToListAsync(ct);
            var only = onlyIds?.ToHashSet();
            foreach (var admin in ids)
            {
                if (only != null && !only.Contains(admin.SuperAdminId)) continue;
                var access = await PlatformPermissionService.LoadAsync(_db, admin.SuperAdminId, ct);
                if (!access.Has(permission)) continue;
                var pref = await PreferenceAsync("SuperAdmin", admin.SuperAdminId, e.Type, ct);
                var key = $"{e.DedupKey}:sa:{admin.SuperAdminId}";
                if (settings.InAppEnabled && pref.InApp)
                    await AddInAppAsync(new Notification { SuperAdminId = admin.SuperAdminId }, e, key, ct);
                var supportEvent = e.Type is NotificationType.SupportTicketCreated or NotificationType.SupportTicketAssigned or NotificationType.SupportTicketReply;
                if (settings.EmailEnabled && pref.Email && !(supportEvent && !settings.SupportEmailToAssignee) && !string.IsNullOrWhiteSpace(admin.Email))
                    await QueueEmailAsync(admin.Email, e, key, ct);
            }
        }

        public async Task NotifyOrganizationAsync(int organizationId, PlatformEvent e, string? emailTo = null, CancellationToken ct = default)
        {
            var settings = await SettingsAsync(ct);
            var pref = await PreferenceAsync("OrganizationAdmin", organizationId, e.Type, ct);
            var key = $"{e.DedupKey}:org:{organizationId}";
            if (settings.InAppEnabled && pref.InApp)
                await AddInAppAsync(new Notification { OrganizationId = organizationId }, e, key, ct);
            if (settings.EmailEnabled && pref.Email && OperationsText.IsEmail(emailTo))
                await QueueEmailAsync(emailTo!.Trim(), e, key, ct);
        }

        private async Task AddInAppAsync(Notification n, PlatformEvent e, string key, CancellationToken ct)
        {
            if (_db.Notifications.Local.Any(x => x.DedupKey == key) || await _db.Notifications.AnyAsync(x => x.DedupKey == key, ct)) return;
            n.Title = Trim(e.Title, 200);
            n.Message = Trim(e.Message, 1000);
            n.NotificationType = e.Type;
            n.ReferenceType = e.ReferenceType;
            n.ReferenceId = e.ReferenceId;
            n.Link = e.Link == null ? null : Trim(e.Link, 300);
            n.DedupKey = Trim(key, 150);
            n.CreatedAt = Now;
            _db.Notifications.Add(n);
        }

        private async Task QueueEmailAsync(string to, PlatformEvent e, string key, CancellationToken ct)
        {
            key = Trim("mail:" + key, 150);
            if (_db.PlatformEmailOutbox.Local.Any(x => x.DedupKey == key) || await _db.PlatformEmailOutbox.AnyAsync(x => x.DedupKey == key, ct)) return;
            var link = e.Link != null && _frontendBase.Length > 0 ? $"{_frontendBase}{e.Link}" : null;
            var html = $"<p>{WebUtility.HtmlEncode(e.Message).Replace("\n", "<br>")}</p>"
                       + (link != null ? $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">Open in Kini EduHub</a></p>" : string.Empty)
                       + "<p style=\"color:#64748b;font-size:12px\">You can change which emails you receive under Notification preferences.</p>"
                       + (await FooterAsync(ct) is { Length: > 0 } footer ? $"<p style=\"color:#94a3b8;font-size:11px\">{WebUtility.HtmlEncode(footer)}</p>" : string.Empty);
            _db.PlatformEmailOutbox.Add(new PlatformEmailOutbox
            {
                ToEmail = to, Subject = Trim(e.Title, 250), HtmlBody = html, DedupKey = key,
                Status = OutboxStatus.Pending, NextAttemptAt = Now, CreatedAt = Now,
            });
        }

        private string? _footer;

        /// <summary>Branding footer text (Platform Settings → Branding), added to platform emails.</summary>
        private async Task<string> FooterAsync(CancellationToken ct)
        {
            if (_footer != null) return _footer;
            var row = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "branding", ct);
            try { _footer = row == null ? "" : System.Text.Json.JsonSerializer.Deserialize<BrandingSettings>(row.ValueJson, OperationsJson.Options)?.FooterText ?? ""; }
            catch (System.Text.Json.JsonException) { _footer = ""; }
            return _footer;
        }

        private async Task<NotificationSettings> SettingsAsync(CancellationToken ct)
        {
            var row = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "notifications", ct);
            if (row == null) return new NotificationSettings();
            try { return System.Text.Json.JsonSerializer.Deserialize<NotificationSettings>(row.ValueJson, OperationsJson.Options) ?? new(); }
            catch (System.Text.Json.JsonException) { return new NotificationSettings(); }
        }

        private async Task<(bool InApp, bool Email)> PreferenceAsync(string type, int id, NotificationType nt, CancellationToken ct)
        {
            var name = nt.ToString();
            var p = await _db.PlatformNotificationPreferences.AsNoTracking()
                .FirstOrDefaultAsync(x => x.RecipientType == type && x.RecipientId == id && x.NotificationType == name, ct);
            return p == null ? (true, true) : (p.InApp, p.Email);
        }

        private static string Trim(string s, int max) => s.Length > max ? s[..max] : s;
    }
}
