using TalentSphereAPI.Services.Assessments;
using TalentSphereAPI.Services;
using Microsoft.AspNetCore.RateLimiting;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.StudentAssessment;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Authorize(Roles = "Student")]
    [Route("api/[controller]")]
    public class StudentAssessmentController : ControllerBase
    {
        private readonly IStudentAssessmentService
            _studentAssessmentService;
        private readonly IExamAttemptService _examAttempts;

        /// <summary>Phase 7I session of this request (an attempt continued from another sign-in is recorded).</summary>
        private string? SessionId => User.FindFirst(JwtService.SessionClaim)?.Value;

        public StudentAssessmentController(
            IStudentAssessmentService studentAssessmentService,
            IExamAttemptService examAttempts)
        {
            _examAttempts = examAttempts;
            _studentAssessmentService =
                studentAssessmentService;
        }

        // ==========================================
        // Get Logged-in Student ID
        // ==========================================

        private bool TryGetStudentId(
            out int studentId)
        {
            studentId = 0;

            // IMPORTANT:
            // Student APIs use the StudentId claim,
            // NOT the universal UserId claim.

            var value =
                User.FindFirst("StudentId")?.Value;

            return int.TryParse(
                value,
                out studentId)
                && studentId > 0;
        }

        // ==========================================
        // Available Assessments
        // ==========================================

        [HttpGet("available")]
        public async Task<IActionResult>
            GetAvailableAssessments()
        {
            if (!TryGetStudentId(out var studentId))
            {
                return Unauthorized(new
                {
                    Message =
                        "Student identity was not found."
                });
            }

            var assessments =
                await _studentAssessmentService
                    .GetAvailableAssessmentsAsync(
                        studentId);

            return Ok(assessments);
        }

        // ==========================================
        // Start Assessment
        // ==========================================

        [HttpPost("start")]
        public async Task<IActionResult>
            StartAssessment(
                StartAssessmentDto dto)
        {
            if (!TryGetStudentId(out var studentId))
            {
                return Unauthorized(new
                {
                    Message =
                        "Student identity was not found."
                });
            }

            try
            {
                var id =
                    await _examAttempts.StartAsync(studentId, dto?.AssessmentId ?? 0, SessionId, HttpContext.RequestAborted);

                return Ok(new
                {
                    Message =
                        "Assessment started successfully.",

                    StudentAssessmentId = id
                });
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new
                {
                    Message = ex.Message
                });
            }
        }

        // ==========================================
        // Get Assessment Questions
        // ==========================================

        [HttpGet("{studentAssessmentId:int}")]
        public async Task<IActionResult>
            GetAssessment(
                int studentAssessmentId)
        {
            if (!TryGetStudentId(out var studentId))
            {
                return Unauthorized(new
                {
                    Message =
                        "Student identity was not found."
                });
            }

            var assessment =
                await _examAttempts.LoadAsync(studentId, studentAssessmentId, SessionId, HttpContext.RequestAborted);

            if (assessment == null)
            {
                return NotFound(new
                {
                    Message =
                        "Assessment not found."
                });
            }

            return Ok(assessment);
        }

        // ==========================================
        // Submit Assessment
        // ==========================================

        [HttpPost("submit")]
        public async Task<IActionResult>
            SubmitAssessment(
                SubmitAssessmentDto dto)
        {
            if (!TryGetStudentId(out var studentId))
            {
                return Unauthorized(new
                {
                    Message =
                        "Student identity was not found."
                });
            }

            try
            {
                var result =
                    await _examAttempts.SubmitAsync(studentId, dto, SessionId, HttpContext.RequestAborted);

                return Ok(result);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new
                {
                    Message = ex.Message
                });
            }
        }

        // ==========================================
        // Result
        // ==========================================

        [HttpGet("result/{studentAssessmentId:int}")]
        public async Task<IActionResult>
            GetResult(
                int studentAssessmentId)
        {
            if (!TryGetStudentId(out var studentId))
            {
                return Unauthorized(new
                {
                    Message =
                        "Student identity was not found."
                });
            }

            var result =
                await _studentAssessmentService
                    .GetResultAsync(
                        studentId,
                        studentAssessmentId);

            if (result == null)
            {
                return NotFound(new
                {
                    Message =
                        "Result not found."
                });
            }

            return Ok(result);
        }

       
            // =====================================================
        // Phase 7J: AUTOSAVE ONE ANSWER
        // PUT /api/StudentAssessment/12/answers/34  { "selectedOptionId": 56 }  (null clears it)
        // Saved answers survive a refresh, a dropped connection or the timer. Refused after the deadline.
        // =====================================================

        public class SaveAnswerInput { public int? SelectedOptionId { get; set; } }

        [HttpPut("{studentAssessmentId:int}/answers/{questionId:int}")]
        [EnableRateLimiting(RateLimitPolicies.ExamActivity)]
        public Task<IActionResult> SaveAnswer(int studentAssessmentId, int questionId, [FromBody] SaveAnswerInput input) =>
            ExamCall(studentId => _examAttempts.SaveAnswerAsync(studentId, studentAssessmentId, questionId, input?.SelectedOptionId, SessionId, HttpContext.RequestAborted));

        // =====================================================
        // Phase 7J: EXAM PAGE ACTIVITY (tab switches, fullscreen exits, copy/paste…)
        // POST /api/StudentAssessment/12/events  { "events": [ { "type": "TabHidden", "count": 1, "clientTime": "…" } ] }
        // Recorded for mentor review only.
        // =====================================================

        public class RecordEventsInput { public List<ExamEventInput>? Events { get; set; } }

        [HttpPost("{studentAssessmentId:int}/events")]
        [EnableRateLimiting(RateLimitPolicies.ExamActivity)]
        public Task<IActionResult> RecordEvents(int studentAssessmentId, [FromBody] RecordEventsInput input) =>
            ExamCall(studentId => _examAttempts.RecordEventsAsync(studentId, studentAssessmentId, input?.Events, SessionId, HttpContext.RequestAborted));

        private async Task<IActionResult> ExamCall<T>(Func<int, Task<T>> action)
        {
            if (!TryGetStudentId(out var studentId))
                return Unauthorized(new { Message = "Student identity was not found." });
            try
            {
                return Ok(await action(studentId));
            }
            catch (UnauthorizedAccessException)
            {
                return NotFound(new { Message = "Assessment attempt not found." });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { Message = ex.Message });
            }
        }
    }
}
