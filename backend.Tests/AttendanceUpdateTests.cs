using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Attendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Repositories.Interfaces;
using TalentSphereAPI.Services;
using TalentSphereAPI.Validators.Attendance;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// PUT /api/Attendance (mentor and organization attendance dialogs). Org 1 has batch 100 with students
    /// 501, 502 (active), 503 (soft-deleted) and 504 (inactive); org 2 has batch 200 with student 601.
    /// Class 7001 is batch 100's, class 7002 is batch 200's.
    /// </summary>
    public class AttendanceUpdateTests
    {
        private readonly string _name = Guid.NewGuid().ToString();

        private ApplicationDbContext Db() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(_name).Options);

        public AttendanceUpdateTests()
        {
            using var db = Db();
            db.Organizations.AddRange(
                new Organization { OrganizationId = 1, OrganizationName = "KINI", Email = "o1@test", Phone = "1", Industry = "Edu", Country = "IN", Website = "x" },
                new Organization { OrganizationId = 2, OrganizationName = "Other", Email = "o2@test", Phone = "2", Industry = "Edu", Country = "IN", Website = "y" });
            db.Courses.AddRange(
                new Course { CourseId = 10, OrganizationId = 1, CourseName = "C10", CourseCode = "C10", Duration = "3m", Level = "x", Price = 1, Status = true },
                new Course { CourseId = 20, OrganizationId = 2, CourseName = "C20", CourseCode = "C20", Duration = "3m", Level = "x", Price = 1, Status = true });
            Batch B(int id, int org, int course) => new()
            {
                BatchId = id, OrganizationId = org, CourseId = course, MentorId = 1, BatchName = $"Batch {id}", Capacity = 30,
                Status = BatchStatus.Active, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2027, 2, 1),
            };
            db.Batches.AddRange(B(100, 1, 10), B(200, 2, 20));
            Student S(int id, int org, int course, int batch, string status = "Active", bool deleted = false) => new()
            {
                StudentId = id, OrganizationId = org, CourseId = course, BatchId = batch, FirstName = $"S{id}", LastName = "Test",
                Email = $"s{id}@test", Phone = "9", PasswordHash = "x", Status = status, IsDeleted = deleted,
            };
            db.Students.AddRange(
                S(501, 1, 10, 100), S(502, 1, 10, 100), S(503, 1, 10, 100, deleted: true), S(504, 1, 10, 100, status: "Inactive"),
                S(601, 2, 20, 200));
            LiveClass L(int id, int batch, int course) => new()
            {
                LiveClassId = id, ClassTitle = $"Class {id}", CourseId = course, BatchId = batch, MentorId = 1, Status = "Live",
                MeetingPlatform = "Zoom", MeetingLink = "https://zoom.test/j/1", ScheduledDate = new DateTime(2026, 12, 6),
                StartTime = TimeSpan.FromHours(10), EndTime = TimeSpan.FromHours(11),
            };
            db.LiveClasses.AddRange(L(7001, 100, 10), L(7002, 200, 20));
            db.SaveChanges();
        }

        private AttendanceService Service(ApplicationDbContext db, string role = "Mentor", string? org = "1")
        {
            var claims = new List<Claim> { new(ClaimTypes.Role, role) };
            if (org != null) claims.Add(new Claim("OrganizationId", org));
            var accessor = new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) },
            };
            return new AttendanceService(new AttendanceRepository(db), db, accessor);
        }

        private int AddRow(int studentId, int liveClassId, AttendanceStatus status = AttendanceStatus.Pending)
        {
            using var db = Db();
            var row = new Attendance
            {
                StudentId = studentId, LiveClassId = liveClassId, Status = status, IsAutoMarked = true,
                FirstJoinTime = new DateTime(2026, 12, 6, 10, 2, 0), LastLeaveTime = new DateTime(2026, 12, 6, 10, 50, 0),
                TotalDurationMinutes = 48, AttendancePercentage = 80m,
            };
            db.Attendances.Add(row);
            db.SaveChanges();
            return row.AttendanceId;
        }

        // ── Request contract (the original 400) ──────────────────────────────────────────────────

        [Fact]
        public void Request_body_has_no_required_navigation_properties()
        {
            // MVC treats every non-nullable reference-type property as [Required]; binding the EF entity made
            // "Student" and "LiveClass" required and every save returned 400.
            var nullability = new NullabilityInfoContext();
            var required = typeof(UpdateAttendanceDto).GetProperties()
                .Where(p => !p.PropertyType.IsValueType && nullability.Create(p).WriteState == NullabilityState.NotNull)
                .Select(p => p.Name)
                .ToList();

            Assert.Empty(required);
        }

        [Fact]
        public void Frontend_payload_binds_to_the_request()
        {
            // Exactly what MentorLiveClasses.saveAttendance / useLiveClasses.submitAttendance send.
            const string json = "{\"studentId\":501,\"liveClassId\":7001,\"status\":\"present\",\"date\":\"2026-12-06\"}";
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

            var request = JsonSerializer.Deserialize<UpdateAttendanceDto>(json, options)!;

            Assert.Equal(501, request.StudentId);
            Assert.Equal(7001, request.LiveClassId);
            Assert.Null(request.AttendanceId);
            Assert.Equal(AttendanceStatus.Present, request.Status);
            Assert.True(new UpdateAttendanceDtoValidator().Validate(request).IsValid);
        }

        [Fact]
        public void Validator_requires_a_way_to_find_the_row()
        {
            var validator = new UpdateAttendanceDtoValidator();

            var missingIds = validator.Validate(new UpdateAttendanceDto { Status = AttendanceStatus.Present });
            Assert.False(missingIds.IsValid);
            Assert.Contains(missingIds.Errors, e => e.PropertyName == nameof(UpdateAttendanceDto.StudentId));
            Assert.Contains(missingIds.Errors, e => e.PropertyName == nameof(UpdateAttendanceDto.LiveClassId));

            Assert.True(validator.Validate(new UpdateAttendanceDto { AttendanceId = 5, Status = AttendanceStatus.Absent }).IsValid);
            Assert.False(validator.Validate(new UpdateAttendanceDto { AttendanceId = 5, Status = (AttendanceStatus)99 }).IsValid);
        }

        // ── Update ───────────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Mentor_marks_a_student_by_student_and_class()
        {
            var id = AddRow(501, 7001);
            using (var db = Db())
                await Service(db).UpdateAttendanceAsync(new UpdateAttendanceDto { StudentId = 501, LiveClassId = 7001, Status = AttendanceStatus.Late });

            using var check = Db();
            var row = check.Attendances.Single(a => a.AttendanceId == id);
            Assert.Equal(AttendanceStatus.Late, row.Status);
            Assert.True(row.IsLate);
            Assert.False(row.IsAutoMarked);
            // Meeting data captured from the platform is kept.
            Assert.Equal(48, row.TotalDurationMinutes);
            Assert.Equal(80m, row.AttendancePercentage);
            Assert.Equal(new DateTime(2026, 12, 6, 10, 2, 0), row.FirstJoinTime);
        }

        [Fact]
        public async Task Update_by_attendance_id_changes_only_that_row()
        {
            var target = AddRow(501, 7001);
            var other = AddRow(502, 7001);
            using (var db = Db())
                await Service(db).UpdateAttendanceAsync(new UpdateAttendanceDto { AttendanceId = target, Status = AttendanceStatus.Absent });

            using var check = Db();
            Assert.Equal(AttendanceStatus.Absent, check.Attendances.Single(a => a.AttendanceId == target).Status);
            Assert.Equal(AttendanceStatus.Pending, check.Attendances.Single(a => a.AttendanceId == other).Status);
        }

        [Fact]
        public async Task Another_organizations_row_is_not_found_and_unchanged()
        {
            var foreign = AddRow(601, 7002);
            using (var db = Db())
            {
                var service = Service(db, org: "1");
                await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                    service.UpdateAttendanceAsync(new UpdateAttendanceDto { StudentId = 601, LiveClassId = 7002, Status = AttendanceStatus.Present }));
                await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                    service.UpdateAttendanceAsync(new UpdateAttendanceDto { AttendanceId = foreign, Status = AttendanceStatus.Present }));
            }

            using var check = Db();
            Assert.Equal(AttendanceStatus.Pending, check.Attendances.Single(a => a.AttendanceId == foreign).Status);
        }

        [Fact]
        public async Task Missing_row_and_deleted_student_are_not_found()
        {
            AddRow(503, 7001);
            using var db = Db();
            var service = Service(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                service.UpdateAttendanceAsync(new UpdateAttendanceDto { StudentId = 502, LiveClassId = 7001, Status = AttendanceStatus.Present }));
            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                service.UpdateAttendanceAsync(new UpdateAttendanceDto { StudentId = 503, LiveClassId = 7001, Status = AttendanceStatus.Present }));
        }

        [Fact]
        public async Task Students_and_callers_without_an_organization_cannot_update()
        {
            var id = AddRow(501, 7001);
            using (var db = Db())
            {
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    Service(db, role: "Student").UpdateAttendanceAsync(new UpdateAttendanceDto { AttendanceId = id, Status = AttendanceStatus.Present }));
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                    Service(db, org: null).UpdateAttendanceAsync(new UpdateAttendanceDto { AttendanceId = id, Status = AttendanceStatus.Present }));
            }

            using var check = Db();
            Assert.Equal(AttendanceStatus.Pending, check.Attendances.Single(a => a.AttendanceId == id).Status);
        }

        // ── Deleted / inactive students ──────────────────────────────────────────────────────────

        [Fact]
        public async Task Starting_a_class_creates_rows_only_for_active_students()
        {
            using (var db = Db())
                await Service(db).CreateAttendanceForLiveClassAsync(7001);

            using var check = Db();
            var students = check.Attendances.Where(a => a.LiveClassId == 7001).Select(a => a.StudentId).OrderBy(x => x).ToList();
            Assert.Equal(new[] { 501, 502 }, students);
        }

        [Fact]
        public async Task Attendance_list_and_dashboard_leave_out_deleted_students()
        {
            AddRow(501, 7001, AttendanceStatus.Present);
            AddRow(503, 7001, AttendanceStatus.Present); // created before the deletion fix
            AddRow(504, 7001, AttendanceStatus.Absent);  // became inactive after attending: history is kept

            using var db = Db();
            var service = Service(db);
            var list = await service.GetAttendanceByLiveClassAsync(7001);
            var dashboard = await service.GetLiveDashboardAsync(7001);

            Assert.Equal(new[] { 501, 504 }, list.Select(a => a.StudentId).OrderBy(x => x));
            Assert.Equal(new[] { 501, 504 }, dashboard.Students.Select(s => s.StudentId).OrderBy(x => x));
            Assert.Equal(1, dashboard.PresentCount);
            Assert.Equal(1, dashboard.AbsentCount);
        }
    }
}
