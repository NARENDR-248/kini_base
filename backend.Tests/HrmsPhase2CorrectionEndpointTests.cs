using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.EmployeeAttendance;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.StaffAttendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>HRMS Phase 2, step 2: endpoint rules, evidence files and the old self-service endpoint.</summary>
    public partial class HrmsPhase2CorrectionTests
    {
        // ------------------------------------------------------------------ endpoint rules

        [Fact]
        public void Endpoints_RolesPermissionsAndFeature()
        {
            var t = typeof(AttendanceCorrectionController);
            Assert.NotNull(t.GetCustomAttribute<StaffAttendanceErrorsAttribute>());
            Assert.NotNull(t.GetCustomAttribute<AuthorizeAttribute>());
            var route = t.GetCustomAttribute<RouteAttribute>()!.Template;
            Assert.Equal(FeatureCodes.HrAttendance, FeatureRouteMap.FeatureFor("/" + route));
            Assert.Equal(FeatureCodes.HrAttendance, FeatureRouteMap.FeatureFor("/api/hr/attendance/changes"));

            foreach (var name in new[] { "Submit", "Mine", "Withdraw", "Upload" })
            {
                var roles = Assert.Single(t.GetMethod(name)!.GetCustomAttributes<AuthorizeAttribute>()).Roles!.Split(',');
                Assert.Equal(new[] { "Employee", "Mentor", "HR" }, roles);
                Assert.Empty(t.GetMethod(name)!.GetCustomAttributes<HasPermissionAttribute>());
            }
            var expected = new Dictionary<string, string> { ["Queue"] = "View", ["Approve"] = "Edit", ["Reject"] = "Edit" };
            foreach (var (name, action) in expected)
            {
                var m = t.GetMethod(name)!;
                Assert.Equal($"Permission:Attendance:{action}", Assert.Single(m.GetCustomAttributes<HasPermissionAttribute>()).Policy);
            }
            // Detail, evidence and history: the service decides (own record, or HR / institute admin).
            foreach (var name in new[] { "Get", "Attachments", "Download", "Changes" })
                Assert.Empty(t.GetMethod(name)!.GetCustomAttributes<AuthorizeAttribute>());
        }

        // ------------------------------------------------------------------ evidence

        private sealed class MemoryStorage : IPrivateFileStorage
        {
            public readonly Dictionary<string, byte[]> Files = new();

            public Task<(StoredImage? Image, string? Error)> SaveImageAsync(IFormFile file, string category, int organizationId, long maxBytes, CancellationToken ct = default) =>
                SaveDocumentAsync(file, category, organizationId, maxBytes, ct);

            public async Task<(StoredImage? File, string? Error)> SaveDocumentAsync(IFormFile file, string category, int organizationId, long maxBytes, CancellationToken ct = default)
            {
                if (file.Length > maxBytes) return (null, "The file must be 5 MB or smaller.");
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms, ct);
                var b = ms.ToArray();
                string? type = b.Length >= 4 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46 ? "application/pdf"
                    : b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 ? "image/png" : null;
                if (type == null) return (null, "Only PDF, JPG, JPEG or PNG files are allowed.");
                var path = $"{category}/{organizationId}/{Guid.NewGuid():N}";
                Files[path] = b;
                return (new StoredImage(path, type, b.Length, "sha"), null);
            }

            public FileStream? OpenRead(string storagePath)
            {
                if (!Files.TryGetValue(storagePath, out var bytes)) return null;
                var path = Path.GetTempFileName();
                File.WriteAllBytes(path, bytes);
                return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.DeleteOnClose);
            }

            public void TryDelete(string? storagePath) { if (storagePath != null) Files.Remove(storagePath); }
        }

        private static IFormFile Pdf(string name = "note.pdf") => Upload(name, new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 });
        private static IFormFile Upload(string name, byte[] bytes) => new FormFile(new MemoryStream(bytes), 0, bytes.Length, "file", name);

        [Fact]
        public async Task Evidence_RequesterAddsWhilePending_ReviewersRead_OthersCant()
        {
            var storage = new MemoryStorage();
            var h = New(storage: storage);
            var req = await h.Svc.SubmitAsync(Mentor, Req(Wed, CorrectionTypes.MissedCheckIn, "09:00"));

            var added = await h.Svc.AddAttachmentAsync(Mentor, req.Id, Pdf("../../gate\u0001pass.pdf"));
            Assert.Equal("gatepass.pdf", added.FileName);
            Assert.Equal("application/pdf", added.ContentType);
            Assert.Equal("attendancecorrections/1", string.Join('/', storage.Files.Keys.Single().Split('/').Take(2)));

            Assert.Equal("INVALID_FILE", (await Refused(() => h.Svc.AddAttachmentAsync(Mentor, req.Id, Upload("x.exe", new byte[] { 0x4D, 0x5A, 1, 2, 3, 4, 5, 6 })))).Code);
            Assert.Equal("VALIDATION_FAILED", (await Refused(() => h.Svc.AddAttachmentAsync(Mentor, req.Id, null))).Code);
            Assert.Equal(404, (await Refused(() => h.Svc.AddAttachmentAsync(Mentor2, req.Id, Pdf()))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.AddAttachmentAsync(Hr, req.Id, Pdf()))).StatusCode);
            await h.Svc.AddAttachmentAsync(Mentor, req.Id, Pdf());
            await h.Svc.AddAttachmentAsync(Mentor, req.Id, Pdf());
            Assert.Equal("TOO_MANY_ATTACHMENTS", (await Refused(() => h.Svc.AddAttachmentAsync(Mentor, req.Id, Pdf()))).Code);
            Assert.Equal(3, (await h.Svc.GetAsync(Hr, req.Id)).AttachmentCount);

            Assert.Equal(3, (await h.Svc.ListAttachmentsAsync(Hr, req.Id)).Count);
            Assert.Equal(3, (await h.Svc.ListAttachmentsAsync(Mentor, req.Id)).Count);
            var (content, type, name) = await h.Svc.OpenAttachmentAsync(Admin, req.Id, added.Id);
            await using (content)
            {
                Assert.Equal("application/pdf", type);
                Assert.Equal("gatepass.pdf", name);
                Assert.Equal(8, content.Length);
            }
            Assert.Equal(404, (await Refused(() => h.Svc.ListAttachmentsAsync(Mentor2, req.Id))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.OpenAttachmentAsync(Mentor2, req.Id, added.Id))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.OpenAttachmentAsync(OtherHr, req.Id, added.Id))).StatusCode);

            // A second request can't reach the first request's file by changing the id in the path.
            var other = await h.Svc.SubmitAsync(Mentor, Req(Tue, CorrectionTypes.MissedCheckIn, "09:00"));
            Assert.Equal(404, (await Refused(() => h.Svc.OpenAttachmentAsync(Mentor, other.Id, added.Id))).StatusCode);

            await h.Svc.RejectAsync(Hr, req.Id, Note("Not enough evidence"));
            Assert.Equal("NOT_PENDING", (await Refused(() => h.Svc.AddAttachmentAsync(Mentor, req.Id, Pdf()))).Code);
        }

        // ------------------------------------------------------------------ the old self-service endpoint (D6)

        private static DateTime Utc(DateOnly d, int h, int m) => DateTime.SpecifyKind(On(d, h, m).AddHours(-5.5), DateTimeKind.Utc);

        [Fact]
        public async Task Legacy_MapsTheOldFormOntoTheWorkflow()
        {
            var h = New();
            var open = Punch(h, 101, Tue, (9, 25));
            var both = Punch(h, 101, Mon, (10, 30), (18, 30));
            var none = Punch(h, 101, Wed, null);
            var others = Punch(h, 102, Tue, (9, 0));

            // The old form sends both times as UTC; the check-in is unchanged, so only the check-out is requested.
            var r1 = await h.Svc.SubmitLegacyAsync(Mentor, open.EmployeeAttendanceId, Utc(Tue, 9, 25), Utc(Tue, 18, 35), "Forgot to check out");
            Assert.Equal(CorrectionTypes.MissedCheckOut, r1.Type);
            Assert.Null(r1.Requested.CheckIn);
            Assert.Equal("18:35", r1.Requested.CheckOut);

            var r2 = await h.Svc.SubmitLegacyAsync(Mentor, both.EmployeeAttendanceId, Utc(Mon, 9, 25), null, "Card reader was down");
            Assert.Equal(CorrectionTypes.PunchTime, r2.Type);
            Assert.Equal("09:25", r2.Requested.CheckIn);

            var r3 = await h.Svc.SubmitLegacyAsync(Mentor, none.EmployeeAttendanceId, On(Wed, 9, 0), On(Wed, 18, 0), "App did not open");
            Assert.Equal(CorrectionTypes.MissedCheckIn, r3.Type);
            Assert.Equal("09:00", r3.Requested.CheckIn);

            Assert.Equal(403, (await Refused(() => h.Svc.SubmitLegacyAsync(Mentor, others.EmployeeAttendanceId, null, On(Tue, 18, 0), "Not mine"))).StatusCode);
            Assert.Equal(404, (await Refused(() => h.Svc.SubmitLegacyAsync(Mentor, 9999, null, On(Tue, 18, 0), "Missing"))).StatusCode);
            Assert.Equal("VALIDATION_FAILED", (await Refused(() => h.Svc.SubmitLegacyAsync(Mentor2, others.EmployeeAttendanceId, null, On(Mon, 18, 0), "Wrong day"))).Code);
            Assert.Equal("WRONG_TYPE", (await Refused(() => h.Svc.SubmitLegacyAsync(Mentor2, others.EmployeeAttendanceId, On(Tue, 8, 0), On(Tue, 18, 0), "Both"))).Code);
            Assert.Equal(3, h.Db.AttendanceCorrectionRequests.Count());
        }

        [Fact]
        public async Task Legacy_Controller_StoresTheRequest_AndNoLongerSendsTheInstituteWideNotification()
        {
            var h = New();
            var open = Punch(h, 101, Tue, (9, 25));
            var notifications = new Mock<IEmployeeAttendanceService>();
            notifications.Setup(s => s.RequestCorrectionAsync(It.IsAny<AttendanceCorrectionRequestDto>())).ReturnsAsync(true);
            var actors = new Mock<IOrganizationActorResolver>();
            actors.Setup(a => a.ResolveAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>())).ReturnsAsync(Mentor);
            var controller = new EmployeeAttendanceController(notifications.Object)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            };

            var ok = await controller.RequestCorrection(new AttendanceCorrectionRequestDto
            {
                EmployeeAttendanceId = open.EmployeeAttendanceId, RequestedCheckOut = Utc(Tue, 18, 35), Reason = "Forgot to check out",
            }, actors.Object, h.Svc);
            Assert.IsType<OkObjectResult>(ok);
            Assert.Equal(CorrectionStatus.Pending, h.Db.AttendanceCorrectionRequests.Single().Status);
            notifications.Verify(s => s.RequestCorrectionAsync(It.IsAny<AttendanceCorrectionRequestDto>()), Times.Never);

            // A duplicate is refused with the workflow's code, and no second notification goes out.
            var dup = Assert.IsType<ObjectResult>(await controller.RequestCorrection(new AttendanceCorrectionRequestDto
            {
                EmployeeAttendanceId = open.EmployeeAttendanceId, RequestedCheckOut = Utc(Tue, 18, 40), Reason = "Again",
            }, actors.Object, h.Svc));
            Assert.Equal(409, dup.StatusCode);
            Assert.Contains("CORRECTION_PENDING", System.Text.Json.JsonSerializer.Serialize(dup.Value));
            notifications.Verify(s => s.RequestCorrectionAsync(It.IsAny<AttendanceCorrectionRequestDto>()), Times.Never);
        }
    }
}
