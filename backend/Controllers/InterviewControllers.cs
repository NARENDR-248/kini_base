using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Services.Interview;

namespace TalentSphereAPI.Controllers
{
    internal static class InterviewResults
    {
        public static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (InterviewException ex)
            {
                return new ObjectResult(new { success = false, code = ex.Code, message = ex.Message, errors = ex.Errors, data = ex.Payload }) { StatusCode = ex.StatusCode };
            }
        }

        public static IActionResult Ok(object data, string message) => new OkObjectResult(new { success = true, message, data });
    }

    /// <summary>
    /// AI Interview Coach for students. The student and institute always come from the login token
    /// (checked by IInterviewAccessGuard); a session id that isn't the student's own is "not found".
    /// </summary>
    [ApiController]
    [Authorize(Roles = "Student")]
    [Route("api/v1/interviews")]
    [EnableRateLimiting(InterviewRateLimits.Read)]
    public class InterviewController : ControllerBase
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IInterviewSessionService _sessions;
        private readonly IInterviewMentorService _mentoring;

        public InterviewController(IInterviewAccessGuard guard, IInterviewSessionService sessions, IInterviewMentorService mentoring)
        {
            _guard = guard;
            _sessions = sessions;
            _mentoring = mentoring;
        }

        /// <summary>Interviews the student's mentors recommended (no mentor comments).</summary>
        [HttpGet("recommendations")]
        public Task<IActionResult> Recommendations(CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var me = await _guard.StudentAsync(User, ct);
            return InterviewResults.Ok(await _mentoring.GetRecommendationsAsync(me, ct), "Mentor recommendations retrieved.");
        });

        [HttpGet("options")]
        public Task<IActionResult> Options(CancellationToken ct) => InterviewResults.Run(async () =>
            InterviewResults.Ok(await _sessions.GetOptionsAsync(await _guard.StudentAsync(User, ct), ct), "Interview options retrieved."));

        [HttpPost("sessions")]
        [EnableRateLimiting(InterviewRateLimits.Start)]
        public Task<IActionResult> Start([FromBody] StartInterviewInput input, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var session = await _sessions.StartAsync(await _guard.StudentAsync(User, ct), input, ct);
            return StatusCode(StatusCodes.Status201Created, new { success = true, message = "Interview started.", data = session });
        });

        [HttpGet("sessions")]
        public Task<IActionResult> History([FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default) => InterviewResults.Run(async () =>
        {
            var me = await _guard.StudentAsync(User, ct);
            return InterviewResults.Ok(await _sessions.GetHistoryAsync(me.StudentId, me.OrganizationId, page, pageSize, ct), "Interview history retrieved.");
        });

        [HttpGet("progress")]
        public Task<IActionResult> Progress([FromQuery] int limit = InterviewSessionService.DefaultProgressSessions, CancellationToken ct = default) => InterviewResults.Run(async () =>
        {
            var me = await _guard.StudentAsync(User, ct);
            return InterviewResults.Ok(await _sessions.GetProgressAsync(me.StudentId, me.OrganizationId, limit, ct), "Interview progress retrieved.");
        });

        [HttpGet("sessions/{sessionId:int}")]
        public Task<IActionResult> Get(int sessionId, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var me = await _guard.StudentAsync(User, ct);
            return InterviewResults.Ok(await _sessions.GetSessionAsync(me.StudentId, me.OrganizationId, sessionId, ct), "Interview retrieved.");
        });

        [HttpPost("sessions/{sessionId:int}/answers")]
        [EnableRateLimiting(InterviewRateLimits.Answer)]
        public Task<IActionResult> Answer(int sessionId, [FromBody] SubmitInterviewAnswerInput input, CancellationToken ct) => InterviewResults.Run(async () =>
            InterviewResults.Ok(await _sessions.SubmitAnswerAsync(await _guard.StudentAsync(User, ct), sessionId, input, ct), input?.Skip == true ? "Question skipped." : "Answer submitted."));

        [HttpPost("sessions/{sessionId:int}/complete")]
        [EnableRateLimiting(InterviewRateLimits.Answer)]
        public Task<IActionResult> Complete(int sessionId, CancellationToken ct) => InterviewResults.Run(async () =>
            InterviewResults.Ok(await _sessions.CompleteAsync(await _guard.StudentAsync(User, ct), sessionId, ct), "Interview completed."));

        [HttpGet("sessions/{sessionId:int}/report")]
        public Task<IActionResult> Report(int sessionId, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var me = await _guard.StudentAsync(User, ct);
            return InterviewResults.Ok(await _sessions.GetReportAsync(me.StudentId, me.OrganizationId, sessionId, ct), "Interview report retrieved.");
        });
    }

    /// <summary>
    /// Interview data and reviews for mentors. Every request re-checks that the student is assigned to the signed-in
    /// mentor (Student.MentorId or the student's batch mentor) in the mentor's institute.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "Mentor")]
    [Route("api/v1/mentor/interviews")]
    [EnableRateLimiting(InterviewRateLimits.Read)]
    public class MentorInterviewController : ControllerBase
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IInterviewSessionService _sessions;

        private readonly IInterviewMentorService _mentoring;

        public MentorInterviewController(IInterviewAccessGuard guard, IInterviewSessionService sessions, IInterviewMentorService mentoring)
        {
            _guard = guard;
            _sessions = sessions;
            _mentoring = mentoring;
        }

        [HttpGet("students")]
        public Task<IActionResult> Students(CancellationToken ct) => InterviewResults.Run(async () =>
            InterviewResults.Ok(await _sessions.GetAssignedStudentsAsync(await _guard.MentorAsync(User, ct), ct), "Assigned students retrieved."));

        [HttpGet("students/{studentId:int}/sessions")]
        public Task<IActionResult> StudentSessions(int studentId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default) => InterviewResults.Run(async () =>
        {
            var mentor = await AuthorizeStudentAsync(studentId, ct);
            return InterviewResults.Ok(await _mentoring.GetStudentSessionsAsync(mentor, studentId, page, pageSize, ct), "Interview history retrieved.");
        });

        [HttpGet("students/{studentId:int}/progress")]
        public Task<IActionResult> StudentProgress(int studentId, [FromQuery] int limit = InterviewSessionService.DefaultProgressSessions, CancellationToken ct = default) => InterviewResults.Run(async () =>
        {
            var mentor = await AuthorizeStudentAsync(studentId, ct);
            return InterviewResults.Ok(await _sessions.GetProgressAsync(studentId, mentor.OrganizationId, limit, ct), "Interview progress retrieved.");
        });

        [HttpGet("sessions/{sessionId:int}/review")]
        public Task<IActionResult> GetReview(int sessionId, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var (mentor, _) = await AuthorizeSessionAsync(sessionId, ct);
            return InterviewResults.Ok(await _mentoring.GetReviewAsync(mentor, sessionId, ct), "Review retrieved.");
        });

        [HttpPut("sessions/{sessionId:int}/review")]
        [EnableRateLimiting(InterviewRateLimits.MentorWrite)]
        public Task<IActionResult> SaveReview(int sessionId, [FromBody] SaveMentorInterviewReviewInput input, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var (mentor, _) = await AuthorizeSessionAsync(sessionId, ct);
            return InterviewResults.Ok(await _mentoring.SaveReviewAsync(mentor, sessionId, input, ct), "Review saved.");
        });

        [HttpGet("sessions/{sessionId:int}")]
        public Task<IActionResult> Session(int sessionId, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var (mentor, studentId) = await AuthorizeSessionAsync(sessionId, ct);
            return InterviewResults.Ok(await _sessions.GetSessionAsync(studentId, mentor.OrganizationId, sessionId, ct), "Interview retrieved.");
        });

        [HttpGet("sessions/{sessionId:int}/report")]
        public Task<IActionResult> Report(int sessionId, CancellationToken ct) => InterviewResults.Run(async () =>
        {
            var (mentor, studentId) = await AuthorizeSessionAsync(sessionId, ct);
            return InterviewResults.Ok(await _sessions.GetReportAsync(studentId, mentor.OrganizationId, sessionId, ct), "Interview report retrieved.");
        });

        private async Task<InterviewMentor> AuthorizeStudentAsync(int studentId, CancellationToken ct)
        {
            var mentor = await _guard.MentorAsync(User, ct);
            if (!await _guard.IsAssignedAsync(mentor, studentId, ct))
                throw new InterviewException(403, "STUDENT_NOT_ASSIGNED", "This student isn't assigned to you.");
            return mentor;
        }

        /// <summary>Sessions of students who aren't assigned to this mentor are reported as not found (no enumeration).</summary>
        private async Task<(InterviewMentor Mentor, int StudentId)> AuthorizeSessionAsync(int sessionId, CancellationToken ct)
        {
            var mentor = await _guard.MentorAsync(User, ct);
            var owner = await _sessions.SessionOwnerAsync(mentor.OrganizationId, sessionId, ct);
            if (owner == null || !await _guard.IsAssignedAsync(mentor, owner.Value, ct))
                throw new InterviewException(404, "SESSION_NOT_FOUND", "Interview not found.");
            return (mentor, owner.Value);
        }
    }
}
