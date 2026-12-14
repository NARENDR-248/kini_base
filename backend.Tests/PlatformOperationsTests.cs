using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Operations;
using Xunit;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin Phase 6: support tickets (isolation, internal notes, attachments, SLA, D10 scope),
    /// announcements (targeting, scheduling, expiry, duplicates), notifications, reports and exports.
    /// Organization A (1) and B (2) are independent; KINI (3) is Legacy.
    /// </summary>
    public class PlatformOperationsTests
    {
        // Friday 27 Nov 2026, 10:00 India time.
        private static readonly DateTimeOffset Friday10Ist = new(2026, 11, 27, 4, 30, 0, TimeSpan.Zero);

        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now;
            public Clock(DateTimeOffset now) => Now = now;
            public override DateTimeOffset GetUtcNow() => Now;
            public void Advance(TimeSpan by) => Now = Now.Add(by);
        }

        /// <summary>In-memory private storage with the same magic-byte rules (PDF, PNG, JPEG).</summary>
        private sealed class MemoryStorage : IPrivateFileStorage
        {
            public readonly Dictionary<string, byte[]> Files = new();

            public Task<(StoredImage? Image, string? Error)> SaveImageAsync(IFormFile file, string category, int organizationId, long maxBytes, CancellationToken ct = default) =>
                SaveDocumentAsync(file, category, organizationId, maxBytes, ct);

            public async Task<(StoredImage? File, string? Error)> SaveDocumentAsync(IFormFile file, string category, int organizationId, long maxBytes, CancellationToken ct = default)
            {
                if (file.Length > maxBytes) return (null, "too large");
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms, ct);
                var b = ms.ToArray();
                string? type = b.Length >= 4 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46 ? "application/pdf"
                    : b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 ? "image/png"
                    : b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 ? "image/jpeg" : null;
                if (type == null) return (null, "Only PDF, JPG, JPEG or PNG files are allowed.");
                var path = $"{category}/{organizationId}/{Guid.NewGuid():N}";
                Files[path] = b;
                return (new StoredImage(path, type, b.Length, "sha"), null);
            }

            public FileStream? OpenRead(string storagePath) => Files.ContainsKey(storagePath) ? CreateTemp(Files[storagePath]) : null;
            public void TryDelete(string? storagePath) { if (storagePath != null) Files.Remove(storagePath); }

            private static FileStream CreateTemp(byte[] bytes)
            {
                var path = Path.GetTempFileName();
                File.WriteAllBytes(path, bytes);
                return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.DeleteOnClose);
            }
        }

        private sealed class World : IDisposable
        {
            public string Name { get; } = Guid.NewGuid().ToString("N");
            public Clock Clock { get; } = new(Friday10Ist);
            public MemoryStorage Storage { get; } = new();
            public ApplicationDbContext Db { get; }

            public World()
            {
                Db = NewDb();
                Seed();
            }

            public ApplicationDbContext NewDb() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Name)
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)).Options);

            public PlatformSettingsService Settings(ApplicationDbContext? db = null) => new(db ?? Db, null, Clock);
            public PlatformNotifier Notifier(ApplicationDbContext? db = null) => new(db ?? Db, null, Clock);
            public SupportTicketService Tickets(ApplicationDbContext? db = null) => new(db ?? Db, Settings(db), Notifier(db), Storage, null, Clock);
            public AnnouncementService Announcements(ApplicationDbContext? db = null) => new(db ?? Db, Notifier(db), Storage, null, Clock);

            public PlatformActor Staff(int id)
            {
                var access = PlatformPermissionService.LoadAsync(Db, id).GetAwaiter().GetResult();
                return new PlatformActor(id, $"Staff {id}", $"s{id}@kini.test", access);
            }

            public static OrgAdminActor Org(int id) => new(id, $"Owner {id}", $"owner{id}@org.test");

            private void Seed()
            {
                Db.Organizations.AddRange(
                    new Organization { OrganizationId = 1, OrganizationName = "Test Institute A", OrganizationCode = "ORG-T001", Email = "a@org.test", Phone = "1", Industry = "Edu", Country = "IN", Website = "", City = "Pune", State = "MH", Status = OrganizationStatus.Active, SubscriptionPolicy = OrganizationSubscriptionPolicy.Enforced, CreatedDate = Friday10Ist.UtcDateTime.AddMonths(-2) },
                    new Organization { OrganizationId = 2, OrganizationName = "Test Institute B", OrganizationCode = "ORG-T002", Email = "b@org.test", Phone = "2", Industry = "Edu", Country = "IN", Website = "", City = "Hyderabad", State = "TS", Status = OrganizationStatus.Active, SubscriptionPolicy = OrganizationSubscriptionPolicy.Enforced, CreatedDate = Friday10Ist.UtcDateTime.AddMonths(-1) },
                    new Organization { OrganizationId = 3, OrganizationName = "KINI", OrganizationCode = "ORG-0001", Email = "k@org.test", Phone = "3", Industry = "Edu", Country = "IN", Website = "", Status = OrganizationStatus.Active, SubscriptionPolicy = OrganizationSubscriptionPolicy.Legacy, CreatedDate = Friday10Ist.UtcDateTime.AddMonths(-6) });
                Db.SubscriptionPlans.AddRange(
                    new SubscriptionPlan { PlanId = 1, Code = "BASIC", Name = "Basic", MonthlyPrice = 1999, AnnualPrice = 19990 },
                    new SubscriptionPlan { PlanId = 2, Code = "PROFESSIONAL", Name = "Professional", MonthlyPrice = 4999, AnnualPrice = 49990 });
                var now = Friday10Ist.UtcDateTime;
                Db.Subscriptions.AddRange(
                    new Subscription { SubscriptionId = 1, OrganizationId = 1, PlanId = 1, PlanName = "Basic", Price = 1999, Status = SubscriptionStatus.Active, BillingCycle = BillingCycle.Monthly, StartDate = now.AddDays(-10), ExpiryDate = now.AddDays(20), IsActive = true },
                    new Subscription { SubscriptionId = 2, OrganizationId = 2, PlanId = 2, PlanName = "Professional", Price = 49990, Status = SubscriptionStatus.Active, BillingCycle = BillingCycle.Annual, StartDate = now.AddDays(-10), ExpiryDate = now.AddDays(355), IsActive = true });

                var codes = new[] { P.SupportView, P.SupportReply, P.SupportAssign, P.SupportResolve, P.SupportManage, P.SupportExport, P.ReportsView, P.ReportsExport,
                    P.RevenueView, P.RevenueExport, P.PaymentsView, P.SubscriptionsView, P.NotificationsView, P.OrganizationsMonitor, P.AnnouncementsView, P.SettingsManage };
                for (var i = 0; i < codes.Length; i++)
                    Db.PlatformPermissions.Add(new PlatformPermission { PermissionId = i + 1, Code = codes[i], Module = codes[i].Split('.')[0], Action = codes[i].Split('.')[1] });
                Db.PlatformRoles.AddRange(
                    new PlatformRole { RoleId = 1, Code = PlatformRole.SuperAdminCode, Name = "Super Admin", IsActive = true },
                    new PlatformRole { RoleId = 2, Code = "PLATFORM_SUPPORT", Name = "Support", IsActive = true },
                    new PlatformRole { RoleId = 3, Code = "PLATFORM_FINANCE", Name = "Finance", IsActive = true },
                    new PlatformRole { RoleId = 4, Code = "PLATFORM_AUDITOR", Name = "Auditor", IsActive = true });
                void Grant(int role, params string[] perms) { foreach (var p in perms) Db.PlatformRolePermissions.Add(new PlatformRolePermission { RoleId = role, PermissionId = Array.IndexOf(codes, p) + 1 }); }
                Grant(2, P.SupportView, P.SupportReply, P.SupportAssign, P.SupportResolve, P.ReportsView, P.NotificationsView, P.AnnouncementsView);
                Grant(3, P.ReportsView, P.ReportsExport, P.RevenueView, P.RevenueExport, P.PaymentsView, P.SubscriptionsView, P.NotificationsView);
                Grant(4, P.SupportView, P.ReportsView, P.NotificationsView, P.OrganizationsMonitor, P.AnnouncementsView);
                Db.SuperAdmins.AddRange(
                    new SuperAdmin { SuperAdminId = 1, Email = "sa@kini.test", FullName = "Super", IsActive = true },
                    new SuperAdmin { SuperAdminId = 2, Email = "sup1@kini.test", FullName = "Support One", IsActive = true },
                    new SuperAdmin { SuperAdminId = 3, Email = "sup2@kini.test", FullName = "Support Two", IsActive = true },
                    new SuperAdmin { SuperAdminId = 4, Email = "fin@kini.test", FullName = "Finance", IsActive = true },
                    new SuperAdmin { SuperAdminId = 5, Email = "aud@kini.test", FullName = "Auditor", IsActive = true });
                Db.PlatformUserRoles.AddRange(
                    new PlatformUserRole { SuperAdminId = 1, RoleId = 1 }, new PlatformUserRole { SuperAdminId = 2, RoleId = 2 },
                    new PlatformUserRole { SuperAdminId = 3, RoleId = 2 }, new PlatformUserRole { SuperAdminId = 4, RoleId = 3 },
                    new PlatformUserRole { SuperAdminId = 5, RoleId = 4 });
                Db.PlatformSettings.Add(new PlatformSetting
                {
                    Key = "support",
                    ValueJson = JsonSerializer.Serialize(new SupportSettings
                    {
                        Categories = new() { "Technical Issues", "Feature Access", "Other" }, DefaultPriority = "Medium", MaxAttachmentMb = 1,
                        BusinessHours = new BusinessHours { TimeZone = "Asia/Kolkata", Days = new() { 1, 2, 3, 4, 5, 6 }, Start = "09:00", End = "18:00" },
                    }, OperationsJson.Options),
                });
                Db.SaveChanges();
            }

            public void Dispose() => Db.Dispose();
        }

        private static IFormFile Upload(string name, byte[] content) =>
            new FormFile(new MemoryStream(content), 0, content.Length, "files", name);

        private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4 test");
        private static readonly byte[] Exe = Encoding.ASCII.GetBytes("MZ\x90\x00 not allowed");

        private static CreateTicketDto Ticket(string subject = "Students cannot log in", string priority = "Medium") => new()
        {
            Subject = subject, Category = "Technical Issues", Description = "Since this morning every student sees an error.",
            Priority = priority, RelatedModule = "Login", ContactEmail = "owner@org.test",
        };

        private static async Task<BillingException> Fails(Func<Task> act) => await Assert.ThrowsAsync<BillingException>(act);

        // =====================================================================
        // SLA arithmetic
        // =====================================================================

        [Fact]
        public void Sla_business_hours_skip_nights_and_sundays()
        {
            var bh = new BusinessHours { TimeZone = "Asia/Kolkata", Days = new() { 1, 2, 3, 4, 5, 6 }, Start = "09:00", End = "18:00" };
            // Friday 17:00 IST + 120 working minutes → Saturday 10:00 IST (04:30 UTC).
            Assert.Equal(new DateTime(2026, 11, 28, 4, 30, 0, DateTimeKind.Utc),
                SupportSla.AddMinutes(new DateTime(2026, 11, 27, 11, 30, 0, DateTimeKind.Utc), 120, bh, false));
            // Saturday 17:30 IST + 60 → Monday 09:30 IST (Sunday is closed).
            Assert.Equal(new DateTime(2026, 11, 30, 4, 0, 0, DateTimeKind.Utc),
                SupportSla.AddMinutes(new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc), 60, bh, false));
            // Round the clock is plain wall-clock time.
            Assert.Equal(new DateTime(2026, 11, 28, 13, 0, 0, DateTimeKind.Utc),
                SupportSla.AddMinutes(new DateTime(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc), 60, bh, true));
            // Saturday 17:00 IST → Monday 10:00 IST = 60 + 60 working minutes.
            Assert.Equal(120, SupportSla.MinutesBetween(new DateTime(2026, 11, 28, 11, 30, 0, DateTimeKind.Utc), new DateTime(2026, 11, 30, 4, 30, 0, DateTimeKind.Utc), bh, false), 3);
        }

        // =====================================================================
        // Support tickets: creation, isolation, privacy
        // =====================================================================

        [Fact]
        public async Task Organization_creates_ticket_with_server_number_sla_and_staff_notification()
        {
            using var w = new World();
            var t = await w.Tickets().CreateAsync(World.Org(1), Ticket(), new[] { Upload("screen.pdf", Pdf) });

            Assert.Equal($"SUP-2026-{t.TicketId:D6}", t.TicketNumber);
            Assert.Equal(1, t.OrganizationId);
            Assert.Equal("Open", t.Status);
            // Medium = 12 working hours: Fri 10:00→18:00 (8h) + Sat 09:00→13:00 (4h) IST = Sat 07:30 UTC.
            Assert.Equal(new DateTime(2026, 11, 28, 7, 30, 0, DateTimeKind.Utc), t.Sla.FirstResponseDueAt);
            Assert.Single(t.Attachments);
            Assert.Contains(t.History, h => h.Action == "Created");
            // Staff with support.assign (Super Admin, both support agents) get one in-app notification each.
            var notified = await w.Db.Notifications.Where(n => n.NotificationType == NotificationType.SupportTicketCreated).Select(n => n.SuperAdminId).ToListAsync();
            Assert.Equal(new int?[] { 1, 2, 3 }, notified.OrderBy(x => x).ToArray());
            Assert.All(await w.Db.Notifications.Where(n => n.SuperAdminId != null).ToListAsync(), n => Assert.Null(n.OrganizationId));
        }

        [Fact]
        public async Task Ticket_validation_rejects_bad_fields_and_unsafe_files()
        {
            using var w = new World();
            var bad = Ticket();
            bad.Category = "Hacking";
            bad.ContactEmail = "not-an-email";
            bad.Subject = "Hi";
            var ex = await Fails(() => w.Tickets().CreateAsync(World.Org(1), bad, null));
            Assert.Equal(400, ex.StatusCode);
            Assert.True(ex.Errors!.ContainsKey("category") && ex.Errors.ContainsKey("contactEmail") && ex.Errors.ContainsKey("subject"));

            var exe = await Fails(() => w.Tickets().CreateAsync(World.Org(1), Ticket(), new[] { Upload("tool.exe", Exe) }));
            Assert.Contains("only PDF", exe.Errors!["attachments"]);
            var disguised = await Fails(() => w.Tickets().CreateAsync(World.Org(1), Ticket(), new[] { Upload("invoice.pdf", Exe) }));
            Assert.Equal(400, disguised.StatusCode);
            var mismatch = await Fails(() => w.Tickets().CreateAsync(World.Org(1), Ticket(), new[] { Upload("photo.png", Pdf) }));
            Assert.Contains("doesn't match", mismatch.Errors!["attachments"]);
            Assert.Empty(w.Storage.Files);   // rejected uploads are cleaned up
        }

        [Fact]
        public async Task Organization_B_cannot_see_reply_or_download_organization_A_tickets()
        {
            using var w = new World();
            var a = await w.Tickets().CreateAsync(World.Org(1), Ticket(), new[] { Upload("a.pdf", Pdf) });
            var attachmentId = a.Attachments[0].AttachmentId;

            Assert.Equal(404, (await Fails(() => w.Tickets().DetailsForOrganizationAsync(2, a.TicketId))).StatusCode);
            Assert.Equal(404, (await Fails(() => w.Tickets().ReplyAsOrganizationAsync(World.Org(2), a.TicketId, "me too", null))).StatusCode);
            Assert.Equal(404, (await Fails(() => w.Tickets().OpenAttachmentForOrganizationAsync(2, a.TicketId, attachmentId))).StatusCode);
            Assert.Empty((await w.Tickets().ListForOrganizationAsync(2, new TicketQuery())).Data);
            Assert.Single((await w.Tickets().ListForOrganizationAsync(1, new TicketQuery())).Data);
            await using var own = (await w.Tickets().OpenAttachmentForOrganizationAsync(1, a.TicketId, attachmentId)).Content;
            Assert.True(own.Length > 0);
        }

        [Fact]
        public async Task Internal_notes_and_internal_files_never_reach_the_organization()
        {
            using var w = new World();
            var t = await w.Tickets().CreateAsync(World.Org(1), Ticket(), null);
            var staff = w.Staff(2);
            var withNote = await w.Tickets().ReplyAsync(staff, t.TicketId, "Customer is on an old browser (internal)", true, false, new[] { Upload("logs.pdf", Pdf) });
            await w.Tickets().ReplyAsync(staff, t.TicketId, "Please clear your cache and retry.", false, false, null);

            Assert.Contains(withNote.Messages, m => m.IsInternal);
            var org = await w.Tickets().DetailsForOrganizationAsync(1, t.TicketId);
            Assert.DoesNotContain(org.Messages, m => m.IsInternal || m.Body.Contains("internal"));
            Assert.Empty(org.Attachments);
            Assert.DoesNotContain(org.History, h => h.Action == "InternalNote");
            Assert.DoesNotContain(org.Messages, m => m.AuthorName == "Support One");   // staff names are hidden
            var internalId = withNote.Attachments.Single().AttachmentId;
            Assert.Equal(404, (await Fails(() => w.Tickets().OpenAttachmentForOrganizationAsync(1, t.TicketId, internalId))).StatusCode);
            // The organization gets a notification for the public reply only.
            Assert.Single(await w.Db.Notifications.Where(n => n.OrganizationId == 1 && n.NotificationType == NotificationType.SupportTicketReply).ToListAsync());
        }

        // =====================================================================
        // Support tickets: workflow, SLA, D10 scope
        // =====================================================================

        [Fact]
        public async Task First_public_reply_records_first_response_and_assigns_the_replier()
        {
            using var w = new World();
            var t = await w.Tickets().CreateAsync(World.Org(1), Ticket(), null);
            w.Clock.Advance(TimeSpan.FromMinutes(45));
            var d = await w.Tickets().ReplyAsync(w.Staff(2), t.TicketId, "Looking into it.", false, false, null);
            Assert.Equal(2, d.AssignedToId);
            Assert.Equal("InProgress", d.Status);
            Assert.Equal(45, d.Sla.FirstResponseMinutes);
            Assert.Equal("Met", d.Sla.FirstResponse);
        }

        [Fact]
        public async Task Waiting_for_organization_pauses_sla_and_reply_resumes_with_shifted_due_time()
        {
            using var w = new World();
            var t = await w.Tickets().CreateAsync(World.Org(1), Ticket(priority: "Critical"), null);   // Critical: 24x7, resolution 8h
            var due = t.Sla.ResolutionDueAt!.Value;
            var asked = await w.Tickets().ReplyAsync(w.Staff(2), t.TicketId, "Which browser do you use?", false, true, null);
            Assert.Equal("WaitingForOrganization", asked.Status);
            Assert.True(asked.Sla.Paused);
            w.Clock.Advance(TimeSpan.FromHours(10));   // longer than the whole resolution target
            Assert.Equal("Paused", (await w.Tickets().DetailsAsync(w.Staff(2), t.TicketId)).Sla.Overall);   // never overdue while paused

            var back = await w.Tickets().ReplyAsOrganizationAsync(World.Org(1), t.TicketId, "Chrome 120", null);
            Assert.Equal("InProgress", back.Status);
            Assert.False(back.Sla.Paused);
            Assert.Equal(due.AddHours(10), back.Sla.ResolutionDueAt!.Value, TimeSpan.FromMinutes(1));
        }

        [Fact]
        public async Task Support_agent_cannot_act_on_a_ticket_assigned_to_someone_else_without_manage()
        {
            using var w = new World();
            var t = await w.Tickets().CreateAsync(World.Org(1), Ticket(), null);
            await w.Tickets().AssignAsync(w.Staff(2), t.TicketId, 2, null);

            var other = w.Staff(3);   // PLATFORM_SUPPORT, no support.manage
            Assert.Equal(403, (await Fails(() => w.Tickets().ReplyAsync(other, t.TicketId, "hello", false, false, null))).StatusCode);
            Assert.Equal(403, (await Fails(() => w.Tickets().ChangeStatusAsync(other, t.TicketId, "Resolved", "done"))).StatusCode);
            Assert.Equal(403, (await Fails(() => w.Tickets().AssignAsync(other, t.TicketId, 3, null))).StatusCode);
            // Reading is allowed (support.view), with internal data.
            Assert.False((await w.Tickets().DetailsAsync(other, t.TicketId)).Can["reply"]);
            // Super Admin (support.manage) can reassign.
            Assert.Equal(3, (await w.Tickets().AssignAsync(w.Staff(1), t.TicketId, 3, "rebalancing")).AssignedToId);
            // The auditor and finance can't be assigned (no support.reply).
            Assert.Equal(400, (await Fails(() => w.Tickets().AssignAsync(w.Staff(1), t.TicketId, 5, null))).StatusCode);
            Assert.Equal(403, (await Fails(() => w.Tickets().ReplyAsync(w.Staff(5), t.TicketId, "auditor", false, false, null))).StatusCode);
        }

        [Fact]
        public async Task Status_rules_resolution_note_reopen_window_and_history()
        {
            using var w = new World();
            var staff = w.Staff(2);
            var t = await w.Tickets().CreateAsync(World.Org(1), Ticket(), null);
            Assert.Equal(400, (await Fails(() => w.Tickets().ChangeStatusAsync(staff, t.TicketId, "Resolved", ""))).StatusCode);
            Assert.Equal(409, (await Fails(() => w.Tickets().ChangeStatusAsync(staff, t.TicketId, "Reopened", "x"))).StatusCode);
            var resolved = await w.Tickets().ChangeStatusAsync(staff, t.TicketId, "Resolved", "Cache cleared on our side.");
            Assert.Equal("Resolved", resolved.Status);
            Assert.NotNull(resolved.ResolvedAt);
            Assert.Single(await w.Db.Notifications.Where(n => n.OrganizationId == 1 && n.NotificationType == NotificationType.SupportTicketResolved).ToListAsync());

            var reopened = await w.Tickets().ReopenAsOrganizationAsync(World.Org(1), t.TicketId, "Still failing for batch 3");
            Assert.Equal("Reopened", reopened.Status);
            Assert.Equal(1, reopened.ReopenCount);
            Assert.Null(reopened.ResolvedAt);

            await w.Tickets().ChangeStatusAsync(staff, t.TicketId, "Resolved", "Fixed the batch mapping.");
            w.Clock.Advance(TimeSpan.FromDays(15));   // past the 14-day reopen window
            Assert.Equal(409, (await Fails(() => w.Tickets().ReopenAsOrganizationAsync(World.Org(1), t.TicketId, "again"))).StatusCode);
            var closed = await w.Tickets().ChangeStatusAsync(staff, t.TicketId, "Closed", null);
            Assert.Equal(409, (await Fails(() => w.Tickets().ReplyAsOrganizationAsync(World.Org(1), t.TicketId, "hello?", null))).StatusCode);
            var actions = closed.History.Select(h => h.Action).ToList();
            Assert.Contains("Created", actions);
            Assert.Contains("Reopened", actions);
            Assert.True(actions.Count(a => a == "StatusChanged") >= 3);
            Assert.Equal(3, await w.Db.PlatformSupportMessages.CountAsync());   // reopen note + 2 resolution messages; nothing deleted
        }

        [Fact]
        public async Task Stats_count_overdue_and_sla_met_only_from_timestamps()
        {
            using var w = new World();
            var t1 = await w.Tickets().CreateAsync(World.Org(1), Ticket(priority: "Critical"), null);   // 60 min, 24x7
            await w.Tickets().CreateAsync(World.Org(2), Ticket(priority: "Low"), null);
            w.Clock.Advance(TimeSpan.FromMinutes(90));
            var stats = await w.Tickets().StatsAsync(w.Staff(1));
            Assert.Equal(2, stats.Total);
            Assert.Equal(1, stats.Overdue);
            Assert.Equal(1, stats.Critical);
            Assert.Null(stats.FirstResponseSlaMetPercent);   // nobody responded yet: no invented compliance
            await w.Tickets().ReplyAsync(w.Staff(2), t1.TicketId, "On it", false, false, null);
            stats = await w.Tickets().StatsAsync(w.Staff(1));
            Assert.Equal(0, stats.FirstResponseSlaMetPercent);   // responded after 90 min against a 60 min target
            Assert.Equal(90, stats.AverageFirstResponseMinutes);
        }

        // =====================================================================
        // Announcements
        // =====================================================================

        private static AnnouncementInputDto Announcement(string scope = "All", List<int>? orgs = null, List<int>? plans = null, params string[] audience) => new()
        {
            Title = "Scheduled maintenance", Body = "<script>alert(1)</script> Platform maintenance on Sunday.", Type = "Maintenance", Priority = "High",
            TargetScope = scope, OrganizationIds = orgs, PlanIds = plans, Audience = audience.Length == 0 ? new() { "OrganizationAdmins" } : audience.ToList(),
        };

        private static FeedViewer Admin(int org) => new("OrganizationAdmin", org, org, Audiences.OrganizationAdmins);

        [Fact]
        public async Task Organization_targeted_announcement_is_visible_only_to_that_organization()
        {
            using var w = new World();
            var svc = w.Announcements();
            var a = await svc.CreateAsync(Announcement("Organizations", new() { 1 }), w.Staff(1));
            Assert.Equal("Draft", a.Status);
            Assert.Empty(await svc.FeedAsync(Admin(1), false));   // drafts are not visible
            await svc.PublishAsync(a.AnnouncementId, w.Staff(1));

            Assert.Single(await svc.FeedAsync(Admin(1), false));
            Assert.Empty(await svc.FeedAsync(Admin(2), false));
            Assert.Empty(await svc.FeedAsync(new FeedViewer("Student", 9, 1, Audiences.Students), false));   // audience not selected
            Assert.Equal(404, (await Fails(() => svc.MarkReadAsync(Admin(2), a.AnnouncementId))).StatusCode);
            await svc.MarkReadAsync(Admin(1), a.AnnouncementId);
            await svc.MarkReadAsync(Admin(1), a.AnnouncementId);   // idempotent
            Assert.True((await svc.FeedAsync(Admin(1), false))[0].IsRead);
            Assert.Equal(1, (await svc.GetAsync(a.AnnouncementId)).ReadCount);
            // In-app notification only for organization A's admin.
            var notes = await w.Db.Notifications.Where(n => n.NotificationType == NotificationType.PlatformMaintenance).ToListAsync();
            Assert.Equal(new int?[] { 1 }, notes.Select(n => n.OrganizationId).ToArray());
            // The body is stored as plain text; clients render it as text, never HTML.
            Assert.Contains("<script>", (await svc.FeedAsync(Admin(1), false))[0].Body);
        }

        [Fact]
        public async Task Plan_targeted_scheduled_announcement_publishes_once_and_expires()
        {
            using var w = new World();
            var svc = w.Announcements();
            var input = Announcement("Plans", plans: new() { 2 });
            input.PublishAt = w.Clock.Now.UtcDateTime.AddHours(1);
            input.ExpiresAt = w.Clock.Now.UtcDateTime.AddDays(2);
            var a = await svc.CreateAsync(input, w.Staff(1));
            Assert.Equal("Scheduled", (await svc.PublishAsync(a.AnnouncementId, w.Staff(1))).Status);
            Assert.Equal(0, await svc.ProcessDueAsync());   // not yet due
            Assert.Empty(await svc.FeedAsync(Admin(2), false));

            w.Clock.Advance(TimeSpan.FromHours(2));
            Assert.Equal(1, await svc.ProcessDueAsync());
            Assert.Equal(0, await svc.ProcessDueAsync());   // no second run, no duplicate notifications
            Assert.Single(await svc.FeedAsync(Admin(2), false));   // Professional
            Assert.Empty(await svc.FeedAsync(Admin(1), false));    // Basic
            Assert.Empty(await svc.FeedAsync(Admin(3), false));    // Legacy KINI has no plan
            Assert.Single(await w.Db.Notifications.Where(n => n.NotificationType == NotificationType.PlatformMaintenance).ToListAsync());

            w.Clock.Advance(TimeSpan.FromDays(3));
            Assert.Empty(await svc.FeedAsync(Admin(2), false));
            Assert.Equal(1, (await svc.StatsAsync()).Expired);
        }

        [Fact]
        public async Task Announcement_validation_and_archive_rules()
        {
            using var w = new World();
            var svc = w.Announcements();
            var bad = Announcement("Organizations", new() { 99 });
            bad.Type = "Spam";
            var ex = await Fails(() => svc.CreateAsync(bad, w.Staff(1)));
            Assert.True(ex.Errors!.ContainsKey("type") && ex.Errors.ContainsKey("organizationIds"));
            var a = await svc.CreateAsync(Announcement(), w.Staff(1));
            await svc.ArchiveAsync(a.AnnouncementId, w.Staff(1));
            Assert.Equal(409, (await Fails(() => svc.PublishAsync(a.AnnouncementId, w.Staff(1)))).StatusCode);
            Assert.Equal(409, (await Fails(() => svc.UpdateAsync(a.AnnouncementId, Announcement(), w.Staff(1)))).StatusCode);
        }

        // =====================================================================
        // Notifications
        // =====================================================================

        [Fact]
        public async Task Notifier_prevents_duplicates_and_respects_preferences()
        {
            using var w = new World();
            var e = new PlatformEvent(NotificationType.SupportTicketCreated, "T", "M", null, ReferenceType.SupportTicket, 1, "evt:1");
            w.Db.PlatformNotificationPreferences.Add(new PlatformNotificationPreference { RecipientType = "SuperAdmin", RecipientId = 3, NotificationType = "SupportTicketCreated", InApp = false, Email = false });
            await w.Db.SaveChangesAsync();
            await w.Notifier().NotifyStaffAsync(e, P.SupportAssign);
            await w.Db.SaveChangesAsync();
            await w.Notifier().NotifyStaffAsync(e, P.SupportAssign);
            await w.Db.SaveChangesAsync();
            var rows = await w.Db.Notifications.Where(n => n.ReferenceId == 1).ToListAsync();
            Assert.Equal(new int?[] { 1, 2 }, rows.Select(r => r.SuperAdminId).OrderBy(x => x).ToArray());   // 3 opted out; no duplicates
            Assert.Equal(2, await w.Db.PlatformEmailOutbox.CountAsync());
        }

        [Fact]
        public async Task Outbox_retries_with_backoff_and_marks_failed_after_five_attempts()
        {
            using var w = new World();
            w.Db.PlatformEmailOutbox.Add(new PlatformEmailOutbox { ToEmail = "x@test", Subject = "s", HtmlBody = "b", DedupKey = "k", NextAttemptAt = w.Clock.Now.UtcDateTime, CreatedAt = w.Clock.Now.UtcDateTime });
            await w.Db.SaveChangesAsync();
            var email = new Mock<IEmailService>();
            email.Setup(m => m.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).ThrowsAsync(new TimeoutException());
            var p = new EmailOutboxProcessor(w.Db, email.Object, w.Clock);
            for (var i = 0; i < 6; i++) { await p.ProcessAsync(); w.Clock.Advance(TimeSpan.FromHours(2)); }
            var m = await w.Db.PlatformEmailOutbox.SingleAsync();
            Assert.Equal(OutboxStatus.Failed, m.Status);
            Assert.Equal(5, m.Attempts);
            Assert.Equal("TimeoutException", m.LastError);
        }

        [Fact]
        public async Task Existing_notification_endpoints_refuse_other_organizations_and_students()
        {
            using var w = new World();
            w.Db.Notifications.Add(new Notification { NotificationId = 50, OrganizationId = 2, Title = "B only", Message = "m", NotificationType = NotificationType.CourseCreated, ReferenceType = ReferenceType.Course });
            await w.Db.SaveChangesAsync();
            var service = new Mock<INotificationService>();
            var controller = new NotificationController(service.Object, w.Db)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, "OrganizationAdmin"), new Claim("OrganizationId", "1"), new Claim(ClaimTypes.NameIdentifier, "1") }, "test")),
                    },
                },
            };
            Assert.IsType<ForbidResult>(await controller.GetOrganizationNotifications(2, new()));
            Assert.IsType<ForbidResult>(await controller.MarkAllOrganizationRead(2));
            Assert.IsType<ForbidResult>(await controller.MarkAsRead(50));
            Assert.IsType<ForbidResult>(await controller.DeleteNotification(50));
            Assert.IsType<ForbidResult>(await controller.GetStudentNotifications(7, new()));
            service.VerifyNoOtherCalls();
        }

        // =====================================================================
        // Reports, permissions and exports
        // =====================================================================

        private static async Task SeedPaymentsAsync(World w)
        {
            var now = w.Clock.Now.UtcDateTime;
            w.Db.SubscriptionOrders.AddRange(
                new SubscriptionOrder { OrderId = 1, OrderNumber = "SO-1", OrganizationId = 1, PlanId = 1, PlanName = "Basic", PlanCode = "BASIC", Kind = SubscriptionOrderKind.New, TotalAmount = 1999 },
                new SubscriptionOrder { OrderId = 2, OrderNumber = "SO-2", OrganizationId = 2, PlanId = 2, PlanName = "Professional", PlanCode = "PROFESSIONAL", Kind = SubscriptionOrderKind.Renewal, TotalAmount = 49990 },
                new SubscriptionOrder { OrderId = 3, OrderNumber = "SO-3", OrganizationId = 2, PlanId = 2, PlanName = "Professional", PlanCode = "PROFESSIONAL", Kind = SubscriptionOrderKind.New, TotalAmount = 4999 });
            w.Db.SubscriptionPayments.AddRange(
                new SubscriptionPayment { PaymentId = 1, OrderId = 1, OrganizationId = 1, Utr = "111122223333", Amount = 1999, Status = PlatformPaymentStatus.Verified, SubmittedAt = now.AddDays(-3), VerifiedAt = now.AddDays(-2), PaidOn = now.AddDays(-3) },
                new SubscriptionPayment { PaymentId = 2, OrderId = 2, OrganizationId = 2, Utr = "444455556666", Amount = 49990, Status = PlatformPaymentStatus.Verified, SubmittedAt = now.AddDays(-3), VerifiedAt = now.AddDays(-1), PaidOn = now.AddDays(-3) },
                new SubscriptionPayment { PaymentId = 3, OrderId = 3, OrganizationId = 2, Utr = "777788889999", Amount = 4999, Status = PlatformPaymentStatus.PendingVerification, SubmittedAt = now.AddDays(-1), PaidOn = now.AddDays(-1) });
            // A student's course fee paid to institute A: never platform revenue.
            w.Db.CoursePayments.Add(new CoursePayment { CoursePaymentId = 1, CourseEnrollmentId = 1, Amount = 250000, Status = EnrollmentPaymentStatus.Verified, PaymentDate = now.AddDays(-1) });
            await w.Db.SaveChangesAsync();
        }

        [Fact]
        public async Task Revenue_report_counts_verified_platform_payments_only()
        {
            using var w = new World();
            await SeedPaymentsAsync(w);
            var reports = new PlatformReportsService(w.Db, w.Settings(), null, null, w.Clock);
            var r = await reports.GetAsync("revenue", new ReportFilters());
            decimal Metric(string key) => r.Metrics.First(m => m.Key == key).Value!.Value;
            Assert.Equal(51989m, Metric("total"));          // 1999 + 49990; pending 4999 and course fees excluded
            Assert.Equal(49990m, Metric("renewal"));
            Assert.Equal(1999m, Metric("new"));
            Assert.Equal(4999m, Metric("pending"));
            Assert.Null(r.Metrics.First(m => m.Key == "refunds").Value);
            // MRR estimate: Basic monthly 1999 + Professional annual 49990 / 12; KINI (Legacy) excluded.
            Assert.Equal(Math.Round(1999m + 49990m / 12m, 2), Metric("mrr"));
            Assert.Contains("Revenue reports", r.Title);
            Assert.Contains("Date range", r.AppliedFilters.Keys);
        }

        [Fact]
        public void Report_permissions_follow_platform_roles()
        {
            using var w = new World();
            var finance = w.Staff(4);
            var support = w.Staff(2);
            var auditor = w.Staff(5);
            PlatformReportsService.RequireView(finance, "revenue");
            PlatformReportsService.RequireExport(finance, "payments");
            Assert.Equal(403, Assert.Throws<BillingException>(() => PlatformReportsService.RequireView(finance, "support")).StatusCode);
            PlatformReportsService.RequireView(support, "support");
            Assert.Equal(403, Assert.Throws<BillingException>(() => PlatformReportsService.RequireView(support, "revenue")).StatusCode);
            Assert.Equal(403, Assert.Throws<BillingException>(() => PlatformReportsService.RequireView(support, "payments")).StatusCode);
            Assert.Equal(403, Assert.Throws<BillingException>(() => PlatformReportsService.RequireExport(support, "organizations")).StatusCode);
            PlatformReportsService.RequireView(auditor, "monitoring");
            PlatformReportsService.RequireView(auditor, "support");
            Assert.Equal(403, Assert.Throws<BillingException>(() => PlatformReportsService.RequireExport(auditor, "support")).StatusCode);
            Assert.Equal(403, Assert.Throws<BillingException>(() => PlatformReportsService.RequireExport(auditor, "organizations")).StatusCode);
        }

        [Fact]
        public async Task Csv_export_has_metadata_respects_filters_and_neutralizes_formulas()
        {
            using var w = new World();
            var org = await w.Db.Organizations.FindAsync(1);
            org!.OrganizationName = "=HYPERLINK(\"http://evil\")";
            await w.Db.SaveChangesAsync();
            await SeedPaymentsAsync(w);
            var reports = new PlatformReportsService(w.Db, w.Settings(), null, null, w.Clock);

            var def = await reports.ExportAsync("organizations", new ReportFilters { OrganizationStatus = "Active", PlanId = 1 });
            using var ms = new MemoryStream();
            await PlatformReportsService.WriteCsvAsync(def, ms, default);
            var csv = Encoding.UTF8.GetString(ms.ToArray());
            Assert.Contains("\"Generated (UTC)\"", csv);
            Assert.Contains("\"Filter: Plan\",\"Basic\"", csv);
            Assert.Contains("\"'=HYPERLINK", csv);
            Assert.DoesNotContain("Test Institute B", csv);   // filter: Basic plan only

            var payments = await reports.ExportAsync("payments", new ReportFilters());
            using var ms2 = new MemoryStream();
            await PlatformReportsService.WriteCsvAsync(payments, ms2, default);
            var text = Encoding.UTF8.GetString(ms2.ToArray());
            Assert.DoesNotContain("111122223333", text);   // UTRs are masked
            Assert.Contains("…3333", text);

            var xlsx = await PlatformReportsService.ExcelAsync(def, default);
            Assert.True(xlsx.Length > 1000 && xlsx[0] == 'P' && xlsx[1] == 'K');
            var pdf = await PlatformReportsService.PdfAsync(payments, default);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
        }

        [Fact]
        public async Task Monitoring_flags_critical_tickets_and_near_expiry()
        {
            using var w = new World();
            await w.Tickets().CreateAsync(World.Org(2), Ticket(priority: "Critical"), null);
            var sub = await w.Db.Subscriptions.FindAsync(1);
            sub!.ExpiryDate = w.Clock.Now.UtcDateTime.AddDays(5);
            await w.Db.SaveChangesAsync();
            var r = await new PlatformReportsService(w.Db, w.Settings(), null, null, w.Clock).GetAsync("monitoring", new ReportFilters());
            var rows = r.Tables[0].Rows;
            Assert.Contains("Open critical ticket", (string)rows.Single(x => (string?)x["code"] == "ORG-T002")["flags"]!);
            Assert.Contains("Expires within 14 days", (string)rows.Single(x => (string?)x["code"] == "ORG-T001")["flags"]!);
            Assert.Equal("Legacy", rows.Single(x => (string?)x["code"] == "ORG-0001")["subscription"]);
        }

        // =====================================================================
        // Settings
        // =====================================================================

        [Fact]
        public async Task Settings_validate_input_and_keep_logo_out_of_json_updates()
        {
            using var w = new World();
            var s = w.Settings();
            var bad = JsonSerializer.SerializeToElement(new { platformName = "Kini", supportEmail = "nope", defaultCurrency = "INR", defaultTimeZone = "Asia/Kolkata" });
            Assert.Equal(400, (await Fails(() => s.UpdateSectionAsync("general", bad, null, 1))).StatusCode);
            Assert.Equal(404, (await Fails(() => s.UpdateSectionAsync("smtp", bad, null, 1))).StatusCode);

            await s.SetLogoAsync("platform/0/logo.png", 1);
            var branding = JsonSerializer.SerializeToElement(new { primaryColor = "#0B2A5B", secondaryColor = "#F97316", footerText = "Hi", logoPath = "../../etc/passwd" });
            var all = await s.UpdateSectionAsync("branding", branding, null, 1);
            Assert.Equal("platform/0/logo.png", all.Branding.LogoPath);   // logo only changes by upload

            var sla = await s.UpdateSlaAsync(new() { new SlaPolicyDto { Priority = "High", FirstResponseMinutes = 120, ResolutionMinutes = 600 } }, 1);
            Assert.Equal(120, sla.Single(p => p.Priority == "High").FirstResponseMinutes);
            Assert.Equal(400, (await Fails(() => s.UpdateSlaAsync(new() { new SlaPolicyDto { Priority = "Low", FirstResponseMinutes = 600, ResolutionMinutes = 60 } }, 1))).StatusCode);
        }

        [Fact]
        public async Task Branding_theme_colours_are_validated_saved_and_shared_with_signed_in_users()
        {
            using var w = new World();
            var s = w.Settings();

            // Branding saved before the theme existed keeps the current Super Admin look.
            Assert.False((await s.PublicInfoAsync()).Branding.ApplyToSuperAdmin);

            var bad = JsonSerializer.SerializeToElement(new { primaryColor = "#1F96B5", secondaryColor = "#0F2D56", accentColor = "teal" });
            var error = await Fails(() => s.UpdateSectionAsync("branding", bad, null, 1));
            Assert.Equal(400, error.StatusCode);

            var theme = JsonSerializer.SerializeToElement(new
            {
                primaryColor = "#1f96b5", secondaryColor = "#0f2d56", accentColor = "#f5a623", backgroundColor = " ", applyToSuperAdmin = true, footerText = "Footer",
            });
            await s.UpdateSectionAsync("branding", theme, null, 1);

            var info = await s.PublicInfoAsync();
            Assert.True(info.Branding.ApplyToSuperAdmin);
            Assert.Equal("#1F96B5", info.Branding.PrimaryColor);
            Assert.Equal("#0F2D56", info.Branding.SecondaryColor);
            Assert.Equal("#F5A623", info.Branding.AccentColor);
            Assert.Null(info.Branding.BackgroundColor);   // blank means "use the default"

            // Uploading a new logo keeps the saved colours (they only change when Super Admin saves).
            await s.SetLogoAsync("platform/0/new.png", 1);
            Assert.Equal("#1F96B5", (await s.PublicInfoAsync()).Branding.PrimaryColor);
        }

        [Fact]
        public async Task Public_info_gives_a_logo_version_that_changes_with_the_logo_and_never_the_path()
        {
            using var w = new World();
            var s = w.Settings();
            var none = await s.PublicInfoAsync();
            Assert.False(none.HasLogo);
            Assert.Null(none.LogoVersion);

            await s.SetLogoAsync("platform/0/first.png", 1);
            var first = await s.PublicInfoAsync();
            Assert.True(first.HasLogo);
            Assert.Null(first.Branding.LogoPath);
            Assert.False(string.IsNullOrEmpty(first.LogoVersion));
            Assert.DoesNotContain("platform", first.LogoVersion);

            await s.SetLogoAsync("platform/0/second.png", 1);
            Assert.NotEqual(first.LogoVersion, (await s.PublicInfoAsync()).LogoVersion);

            await s.SetLogoAsync(null, 1);
            var removed = await s.PublicInfoAsync();
            Assert.False(removed.HasLogo);
            Assert.Null(removed.LogoVersion);
        }

        [Fact]
        public void Overview_hides_collections_from_viewers_without_revenue_view()
        {
            ReportDto Report() => new()
            {
                Section = "overview",
                Metrics = { new() { Key = "organizations" }, new() { Key = "collections" } },
                Charts = { new() { Key = "orgGrowth" }, new() { Key = "collections" } },
            };
            PlatformActor Actor(params string[] perms) =>
                new(9, "x", "x@kini.test", new PlatformAccess(9, true, perms.ToHashSet(), new List<string>()));

            var support = PlatformReportsService.ForViewer(Actor("reports.view", "support.view"), Report());
            Assert.DoesNotContain(support.Metrics, m => m.Key == "collections");
            Assert.DoesNotContain(support.Charts, c => c.Key == "collections");
            Assert.Contains(support.Metrics, m => m.Key == "organizations");

            var finance = PlatformReportsService.ForViewer(Actor("reports.view", "revenue.view"), Report());
            Assert.Contains(finance.Metrics, m => m.Key == "collections");
            Assert.Contains(finance.Charts, c => c.Key == "collections");
        }

        [Fact]
        public void Dashboard_hides_revenue_and_audit_from_roles_without_those_permissions()
        {
            SuperAdminPlatformDashboardDto Dash() => new()
            {
                SubscriptionRevenueThisMonth = 1999, SubscriptionRevenueTotal = 1999, SubscriptionRevenueLast12Months = 1999, PendingPlatformPayments = 2,
                MonthlyRevenue = { new() { Month = "2026-11", Value = 1999 } },
                UpcomingRenewals = { new() { PlanName = "Basic", Price = 1999 } },
                RecentActivity = { new() { Action = "SignIn" } },
            };
            PlatformAccess Access(params string[] perms) => new(9, true, perms.ToHashSet(), new List<string>());

            var support = SuperAdminPlatformService.ForViewer(Dash(), Access("dashboard.view", "support.view"));
            Assert.False(support.CanViewRevenue);
            Assert.False(support.CanViewAudit);
            Assert.Equal(0, support.SubscriptionRevenueThisMonth + support.SubscriptionRevenueTotal + support.SubscriptionRevenueLast12Months);
            Assert.Empty(support.MonthlyRevenue);
            Assert.Equal(0, support.UpcomingRenewals.Single().Price);
            Assert.Equal(0, support.PendingPlatformPayments);
            Assert.Empty(support.RecentActivity);

            var finance = SuperAdminPlatformService.ForViewer(Dash(), Access("dashboard.view", "revenue.view", "payments.view"));
            Assert.True(finance.CanViewRevenue);
            Assert.Equal(1999, finance.SubscriptionRevenueThisMonth);
            Assert.Single(finance.MonthlyRevenue);
            Assert.Equal(2, finance.PendingPlatformPayments);
            Assert.Empty(finance.RecentActivity);
        }
    }
}
