using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.ModuleProgress;
using TalentSphereAPI.Services.StaffAttendance;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Teaching records: mentors' correction requests and additional work ("my"), and the institute's overview,
    /// workload report and reviews. Institute endpoints need the Attendance permission and, on top of it, the shared
    /// staff-attendance rule ([StaffAttendanceAccess]: the institute admin or HR of the same institute only), checked
    /// before anything is read or decided. Nobody decides on their own teaching record.
    /// </summary>
    [ApiController]
    [Authorize]
    [ModuleProgressErrors]
    [StaffAttendanceErrors]
    [Route("api/v1/teaching")]
    public class TeachingReviewController : ControllerBase
    {
        private readonly IProgressActorResolver _actors;
        private readonly ITeachingReviewService _teaching;
        private readonly ITeachingReviewSubjects _subjects;

        public TeachingReviewController(IProgressActorResolver actors, ITeachingReviewService teaching, ITeachingReviewSubjects subjects)
        {
            _actors = actors;
            _teaching = teaching;
            _subjects = subjects;
        }

        private IAttendanceMonthGate Gate =>
            HttpContext.RequestServices.GetService(typeof(IAttendanceMonthGate)) as IAttendanceMonthGate
            ?? new AttendanceMonthGate((TalentSphereAPI.Data.ApplicationDbContext)HttpContext.RequestServices.GetService(typeof(TalentSphereAPI.Data.ApplicationDbContext))!);

        /// <summary>
        /// Before a decision: 403 when the record is the caller's own teaching (a staff member who is also a mentor);
        /// 409 when the class's day is in a locked month (Step 6). Otherwise the month gate, held until the decision is saved.
        /// </summary>
        private async Task<(IActionResult? Refused, IAsyncDisposable? Gate)> GuardAsync(TeachingReviewKind kind, int id)
        {
            var caller = StaffAttendanceAccessAttribute.Caller(HttpContext);
            var org = caller.Actor.OrganizationId;
            var subject = await _subjects.FindAsync(org, kind, id, Ct);
            if (subject == null) return (null, null); // not this institute's record: the service answers 404
            if (subject.MentorEmployeeId is int owner && caller.EmployeeId == owner)
                return (StatusCode(403, new { success = false, code = "OWN_RECORD", message = "You can't review your own teaching." }), null);
            var gate = Gate;
            var held = await gate.EnterAsync(org, new[] { subject.Date }, Ct);
            if (await gate.IsLockedAsync(org, subject.Date, Ct))
            {
                await held.DisposeAsync();
                return (StatusCode(409, new { success = false, code = "MONTH_LOCKED", message = "This class is in a locked month, so its review can't change." }), null);
            }
            return (null, held);
        }

        private CancellationToken Ct => HttpContext.RequestAborted;
        private Task<ProgressActor> ActorAsync() => _actors.ResolveAsync(User, Ct);
        private static OkObjectResult Data(object? data, string? message = null) => new(new { success = true, message, data });

        // ── Mentor ───────────────────────────────────────────────────────────────────────────────

        [HttpGet("my/corrections")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> MyCorrections() => Data(await _teaching.MyCorrectionsAsync(await ActorAsync(), Ct));

        [HttpPost("my/classes/{liveClassId:int}/corrections")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> RequestCorrection(int liveClassId, [FromBody] CreateSessionCorrectionDto dto) =>
            Data(await _teaching.RequestCorrectionAsync(await ActorAsync(), liveClassId, dto, Ct), "Correction sent for review.");

        [HttpDelete("my/corrections/{id:int}")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> WithdrawCorrection(int id)
        {
            await _teaching.WithdrawCorrectionAsync(await ActorAsync(), id, Ct);
            return Data(null, "Correction withdrawn.");
        }

        [HttpGet("my/work")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> MyWork([FromQuery] string from, [FromQuery] string to) =>
            Data(await _teaching.MyWorkLogsAsync(await ActorAsync(), from, to, Ct));

        [HttpPost("my/work")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> AddWork([FromBody] CreateWorkLogDto dto) =>
            Data(await _teaching.AddWorkLogAsync(await ActorAsync(), dto, Ct), "Work sent for approval.");

        [HttpDelete("my/work/{id:int}")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> WithdrawWork(int id)
        {
            await _teaching.WithdrawWorkLogAsync(await ActorAsync(), id, Ct);
            return Data(null, "Work entry withdrawn.");
        }

        // ── Institute ────────────────────────────────────────────────────────────────────────────

        /// <summary>Classes, outcomes and mentor workload between two dates (at most 92 days).</summary>
        [HttpGet("overview")]
        [HasPermission("Attendance", "View")]
        [StaffAttendanceAccess]
        public async Task<IActionResult> Overview([FromQuery] string from, [FromQuery] string to, [FromQuery] int? mentorId,
            [FromQuery] int? courseId, [FromQuery] int? batchId) =>
            Data(await _teaching.OverviewAsync(await ActorAsync(), from, to, mentorId, courseId, batchId, Ct));

        /// <summary>Every mentor's free time and classes on a day; with start and end, also who is free then.</summary>
        [HttpGet("mentor-day")]
        [HasPermission("Attendance", "View")]
        [StaffAttendanceAccess]
        public async Task<IActionResult> MentorDay([FromQuery] string date, [FromQuery] string? start, [FromQuery] string? end) =>
            Data(await _teaching.MentorDayAsync(await ActorAsync(), date, start, end, Ct));

        [HttpGet("review-queue")]
        [HasPermission("Attendance", "View")]
        [StaffAttendanceAccess]
        public async Task<IActionResult> Queue() => Data(await _teaching.QueueAsync(await ActorAsync(), Ct));

        [HttpPut("sessions/{id:int}/review")]
        [HasPermission("Attendance", "Edit")]
        [StaffAttendanceAccess]
        public async Task<IActionResult> ReviewSession(int id, [FromBody] ReviewDecisionDto dto)
        {
            var (refused, gate) = await GuardAsync(TeachingReviewKind.Session, id);
            if (refused != null) return refused;
            await using (gate) await _teaching.ReviewSessionAsync(await ActorAsync(), id, dto, Ct);
            return Data(null, dto.Approve ? "Session verified." : "Session rejected.");
        }

        [HttpPut("corrections/{id:int}/review")]
        [HasPermission("Attendance", "Edit")]
        [StaffAttendanceAccess]
        public async Task<IActionResult> ReviewCorrection(int id, [FromBody] ReviewDecisionDto dto)
        {
            var (refused, gate) = await GuardAsync(TeachingReviewKind.Correction, id);
            if (refused != null) return refused;
            await using (gate) await _teaching.ReviewCorrectionAsync(await ActorAsync(), id, dto, Ct);
            return Data(null, dto.Approve ? "Correction approved." : "Correction rejected.");
        }

        [HttpPut("work/{id:int}/review")]
        [HasPermission("Attendance", "Edit")]
        [StaffAttendanceAccess]
        public async Task<IActionResult> ReviewWork(int id, [FromBody] ReviewDecisionDto dto)
        {
            var (refused, gate) = await GuardAsync(TeachingReviewKind.WorkLog, id);
            if (refused != null) return refused;
            await using (gate) await _teaching.ReviewWorkLogAsync(await ActorAsync(), id, dto, Ct);
            return Data(null, dto.Approve ? "Work approved." : "Work rejected.");
        }
    }
}
