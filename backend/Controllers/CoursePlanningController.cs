using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.ModuleProgress;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Course planning and mentor availability. The organization and role come from the token: mentors only see
    /// their own courses and availability; institute staff pass a mentorId to look at a mentor.
    /// </summary>
    [ApiController]
    [Authorize]
    [ModuleProgressErrors]
    [Route("api/v1/course-planning")]
    public class CoursePlanningController : ControllerBase
    {
        private readonly IProgressActorResolver _actors;
        private readonly ICoursePlanningService _planning;
        private readonly IClassSchedulingService _scheduling;
        private readonly IClassSessionService _sessions;

        public CoursePlanningController(IProgressActorResolver actors, ICoursePlanningService planning, IClassSchedulingService scheduling,
            IClassSessionService sessions)
        {
            _sessions = sessions;
            _actors = actors;
            _planning = planning;
            _scheduling = scheduling;
        }

        private CancellationToken Ct => HttpContext.RequestAborted;
        private Task<ProgressActor> ActorAsync() => _actors.ResolveAsync(User, Ct);
        private static OkObjectResult Data(object? data, string? message = null) => new(new { success = true, message, data });

        /// <summary>Courses and batches for the planning page (and the mentor list for institute staff).</summary>
        [HttpGet("context")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> Context([FromQuery] int? mentorId) =>
            Data(await _planning.GetContextAsync(await ActorAsync(), mentorId, Ct));

        /// <summary>Plan summary for a course, optionally for one batch. All figures are calculated on the server.</summary>
        [HttpGet("summary")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> Summary([FromQuery] int courseId, [FromQuery] int? batchId) =>
            Data(await _planning.GetPlanSummaryAsync(await ActorAsync(), courseId, batchId, Ct));

        /// <summary>The mentor's classes and institute holidays between two dates (yyyy-MM-dd, at most 62 days).</summary>
        [HttpGet("calendar")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> Calendar([FromQuery] int? mentorId, [FromQuery] string from, [FromQuery] string to, [FromQuery] int? courseId, [FromQuery] int? batchId) =>
            Data(await _planning.GetCalendarAsync(await ActorAsync(), mentorId, from, to, courseId, batchId, Ct));

        [HttpGet("availability")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> Availability([FromQuery] int? mentorId) =>
            Data(await _planning.GetAvailabilityAsync(await ActorAsync(), mentorId, Ct));

        /// <summary>Replaces the weekly pattern. 409 AVAILABILITY_CONFLICTS lists classes outside it unless acknowledged.</summary>
        [HttpPut("availability")]
        [HasPermission("LiveClass", "Add")]
        public async Task<IActionResult> SaveAvailability([FromQuery] int? mentorId, [FromBody] SaveWeeklyAvailabilityDto dto) =>
            Data(await _planning.SaveWeeklyAvailabilityAsync(await ActorAsync(), mentorId, dto, Ct), "Availability saved.");

        [HttpPost("availability/exceptions")]
        [HasPermission("LiveClass", "Add")]
        public async Task<IActionResult> AddException([FromQuery] int? mentorId, [FromBody] CreateAvailabilityExceptionDto dto) =>
            Data(await _planning.AddExceptionAsync(await ActorAsync(), mentorId, dto, Ct), "Exception added.");

        [HttpDelete("availability/exceptions/{exceptionId:int}")]
        [HasPermission("LiveClass", "Add")]
        public async Task<IActionResult> RemoveException(int exceptionId) =>
            Data(await _planning.RemoveExceptionAsync(await ActorAsync(), exceptionId, Ct), "Exception removed.");

        // ── Scheduling ──────────────────────────────────────────────────────────────────────────

        /// <summary>Checks a class (or weekly series) without creating it: availability, leave, holidays, clashes.</summary>
        [HttpPost("classes/check")]
        [HasPermission("LiveClass", "Add")]
        public async Task<IActionResult> CheckClass([FromBody] ScheduleClassDto dto) =>
            Data(await _scheduling.CheckAsync(await ActorAsync(), dto, Ct));

        /// <summary>Schedules a class or a weekly series. 400 SCHEDULE_BLOCKED lists what stands in the way.</summary>
        [HttpPost("classes")]
        [HasPermission("LiveClass", "Add")]
        public async Task<IActionResult> ScheduleClass([FromBody] ScheduleClassDto dto)
        {
            var result = await _scheduling.ScheduleAsync(await ActorAsync(), dto, Ct);
            return Data(result, result.LiveClassIds.Count == 1 ? "Class scheduled." : $"{result.LiveClassIds.Count} classes scheduled.");
        }

        /// <summary>Moves a class (with a reason). Send the class's version; 409 CLASS_CHANGED if it moved meanwhile.</summary>
        [HttpPut("classes/{liveClassId:int}/reschedule")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> Reschedule(int liveClassId, [FromBody] RescheduleClassDto dto)
        {
            var result = await _scheduling.RescheduleAsync(await ActorAsync(), liveClassId, dto, Ct);
            return Data(result, dto.CheckOnly ? null : "Class rescheduled.");
        }

        [HttpPut("classes/{liveClassId:int}/cancel")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> Cancel(int liveClassId, [FromBody] CancelClassDto dto)
        {
            await _scheduling.CancelAsync(await ActorAsync(), liveClassId, dto, Ct);
            return Data(null, "Class cancelled.");
        }

        [HttpGet("classes/{liveClassId:int}/history")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> History(int liveClassId) =>
            Data(await _scheduling.HistoryAsync(await ActorAsync(), liveClassId, Ct));

        // ── Class check-in / check-out and teaching hours ─────────────────────────────────────────

        private SessionClient Client() => new(
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        /// <summary>The class with its check-in session, start rules and End Class context.</summary>
        [HttpGet("classes/{liveClassId:int}/session")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> Session(int liveClassId) =>
            Data(await _sessions.GetClassroomAsync(await ActorAsync(), liveClassId, Ct));

        /// <summary>The mentor's running class, if any (null otherwise).</summary>
        [HttpGet("sessions/active")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> ActiveSession() =>
            Data(await _sessions.GetActiveAsync(await ActorAsync(), Ct));

        /// <summary>Start Class: check-in on the server clock. 409 ACTIVE_SESSION when another class is running.</summary>
        [HttpPost("classes/{liveClassId:int}/start")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> StartClass(int liveClassId) =>
            Data(await _sessions.StartAsync(await ActorAsync(), liveClassId, Client(), Ct), "Class started.");

        /// <summary>End Class: check-out plus the completion report, in one transaction. Repeating it is safe.</summary>
        [HttpPost("classes/{liveClassId:int}/end")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> EndClass(int liveClassId, [FromBody] EndClassDto dto) =>
            Data(await _sessions.EndAsync(await ActorAsync(), liveClassId, dto, Client(), Ct), "Class ended.");

        /// <summary>Teaching time between two dates; only verified sessions count. Mentors see their own.</summary>
        [HttpGet("teaching-hours")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> TeachingHours([FromQuery] int? mentorId, [FromQuery] string from, [FromQuery] string to) =>
            Data(await _sessions.TeachingHoursAsync(await ActorAsync(), mentorId, from, to, Ct));

        [HttpGet("teaching-policy")]
        [HasPermission("LiveClass", "View")]
        public async Task<IActionResult> TeachingPolicy() =>
            Data(await _sessions.GetPolicyAsync(await ActorAsync(), Ct));

        /// <summary>Institute admins only.</summary>
        [HttpPut("teaching-policy")]
        [HasPermission("LiveClass", "Edit")]
        public async Task<IActionResult> SaveTeachingPolicy([FromBody] TeachingPolicyDto dto) =>
            Data(await _sessions.SavePolicyAsync(await ActorAsync(), dto, Ct), "Teaching policy saved.");
    }
}
