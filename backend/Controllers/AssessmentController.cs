using TalentSphereAPI.Services.Assessments;
using TalentSphereAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.Assessment;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class AssessmentController : ControllerBase
    {
        private readonly IAssessmentService _assessmentService;
        private readonly IStudentAssessmentService _studentAssessmentService;
        private readonly ITenantGuard _tenant;
        private readonly ExamMonitorService? _monitor;
        private readonly ApplicationDbContext? _db;

        public AssessmentController(
            IAssessmentService assessmentService,
            IStudentAssessmentService studentAssessmentService,
            ITenantGuard tenant,
            ExamMonitorService? monitor = null,
            ApplicationDbContext? db = null)
        {
            _monitor = monitor;
            _db = db;
            _assessmentService = assessmentService;
            _studentAssessmentService = studentAssessmentService;
            _tenant = tenant;
        }

        // Tenant isolation: an assessment belongs to its course's organization.
        private static IActionResult AssessmentNotFound() => new NotFoundObjectResult(new { Message = "Assessment not found." });

        private async Task<IActionResult?> RequireOwnCourseAndBatchAsync(int courseId, int batchId)
        {
            if (!await _tenant.OwnsCourseAsync(courseId)) return new BadRequestObjectResult(new { Message = "Course not found." });
            if (!await _tenant.OwnsBatchAsync(batchId)) return new BadRequestObjectResult(new { Message = "Batch not found." });
            return null;
        }

        // =====================================================
        // GET ALL
        // Assessments -> View
        // =====================================================

        [HttpGet]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult> GetAll()
        {
            var own = await _tenant.AssessmentIdsAsync();
            var assessments =
                (await _assessmentService.GetAllAsync()).Where(a => own.Contains(a.AssessmentId)).ToList();

            return Ok(assessments);
        }

        // =====================================================
        // GET BY ID
        // Assessments -> View
        // =====================================================

        [HttpGet("{id:int}")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult> GetById(int id)
        {
            if (!await _tenant.OwnsAssessmentAsync(id)) return AssessmentNotFound();

            var assessment =
                await _assessmentService.GetByIdAsync(id);

            if (assessment == null)
            {
                return NotFound(new
                {
                    Message = "Assessment not found."
                });
            }

            return Ok(assessment);
        }

        // =====================================================
        // CREATE
        // Assessments -> Add
        // =====================================================

        [HttpPost]
        [HasPermission("Assessments", "add")]
        public async Task<IActionResult> Create(
            CreateAssessmentDto dto)
        {
            if (await RequireOwnCourseAndBatchAsync(dto.CourseId, dto.BatchId) is { } refused) return refused;

            try
            {
                var id =
                    await _assessmentService.CreateAsync(dto);

                return Ok(new
                {
                    Message =
                        "Assessment created successfully.",

                    AssessmentId = id
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        // =====================================================
        // UPDATE
        // Assessments -> Edit
        // =====================================================

        [HttpPut("{id:int}")]
        [HasPermission("Assessments", "edit")]
        public async Task<IActionResult> Update(
            int id,
            UpdateAssessmentDto dto)
        {
            if (!await _tenant.OwnsAssessmentAsync(id)) return AssessmentNotFound();
            if (await RequireOwnCourseAndBatchAsync(dto.CourseId, dto.BatchId) is { } refused) return refused;

            try
            {
                var updated =
                    await _assessmentService.UpdateAsync(
                        id,
                        dto);

                if (!updated)
                {
                    return NotFound(new
                    {
                        Message =
                            "Assessment not found."
                    });
                }

                return Ok(new
                {
                    Message =
                        "Assessment updated successfully."
                });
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
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        // =====================================================
        // PUBLISH
        // Assessments -> Edit
        // =====================================================

        [HttpPost("{id:int}/publish")]
        [HasPermission("Assessments", "edit")]
        public async Task<IActionResult> Publish(int id)
        {
            if (!await _tenant.OwnsAssessmentAsync(id)) return AssessmentNotFound();

            try
            {
                var published =
                    await _assessmentService.PublishAsync(id);

                if (!published)
                {
                    return NotFound(new
                    {
                        Message =
                            "Assessment not found."
                    });
                }

                return Ok(new
                {
                    Message =
                        "Assessment published successfully."
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        // =====================================================
        // DELETE
        // Assessments -> Delete
        // =====================================================

        [HttpDelete("{id:int}")]
        [HasPermission("Assessments", "delete")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await _tenant.OwnsAssessmentAsync(id)) return AssessmentNotFound();

            try
            {
                var deleted =
                    await _assessmentService.DeleteAsync(id);

                if (!deleted)
                {
                    return NotFound(new
                    {
                        Message =
                            "Assessment not found."
                    });
                }

                return Ok(new
                {
                    Message =
                        "Assessment deleted successfully."
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        // =====================================================
        // ORGANIZATION - STUDENT ASSESSMENT PERFORMANCE
        // =====================================================
        //
        // Organization can view a student's complete
        // assessment history and results.
        //
        // Permission:
        // Assessments -> View
        // =====================================================

        [HttpGet("students/{studentId:int}/performance")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult>
            GetStudentAssessmentPerformance(
                int studentId)
        {
            if (studentId > 0 && !await _tenant.OwnsStudentAsync(studentId))
                return NotFound(new { Message = "Student was not found in your organization." });
            if (studentId <= 0)
            {
                return BadRequest(new
                {
                    Message = "Invalid student ID."
                });
            }

            var result =
                await _studentAssessmentService
                    .GetStudentAssessmentPerformanceAsync(
                        studentId);

            if (result == null)
            {
                return NotFound(new
                {
                    Message =
                        "Student was not found in your organization."
                });
            }

            return Ok(result);
        }
        // =====================================================
        // ORGANIZATION - ALL STUDENTS RESULTS FOR ASSESSMENT
        // =====================================================
        //
        // Returns every student assigned to the selected
        // assessment.
        //
        // Students who did not attempt the assessment are
        // returned as "Unavailable".
        //
        // Example:
        // GET /api/Assessment/5/students/results
        //
        // Search:
        // GET /api/Assessment/5/students/results?search=hari
        //
        // Pagination:
        // GET /api/Assessment/5/students/results?pageNumber=1&pageSize=10
        //
        // =====================================================

        [HttpGet("{assessmentId:int}/students/results")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult>
            GetAssessmentStudentResults(
                int assessmentId,
                [FromQuery] string? search = null,
                [FromQuery] int pageNumber = 1,
                [FromQuery] int pageSize = 10)
        {
            if (assessmentId > 0 && !await _tenant.OwnsAssessmentAsync(assessmentId)) return AssessmentNotFound();
            if (assessmentId <= 0)
            {
                return BadRequest(new
                {
                    Message = "Invalid assessment ID."
                });
            }

            if (pageNumber <= 0)
            {
                return BadRequest(new
                {
                    Message = "Page number must be greater than zero."
                });
            }

            if (pageSize <= 0 || pageSize > 100)
            {
                return BadRequest(new
                {
                    Message =
                        "Page size must be between 1 and 100."
                });
            }

            var result =
                await _studentAssessmentService
                    .GetAssessmentStudentResultsAsync(
                        assessmentId,
                        search,
                        pageNumber,
                        pageSize);

            if (result == null)
            {
                return NotFound(new
                {
                    Message =
                        "Assessment was not found in your organization."
                });
            }

            return Ok(result);
        }
            // =====================================================
        // Phase 7J: EXAM SECURITY (mentors and institute admins)
        // Same permission module and institute check as the rest of this controller.
        // =====================================================

        private string Reviewer =>
            $"{User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "User"}:{User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value}";

        private async Task<bool> OwnsAttemptAsync(int attemptId) =>
            await _monitor!.AssessmentOfAttemptAsync(attemptId, HttpContext.RequestAborted) is int assessmentId
            && await _tenant.OwnsAssessmentAsync(assessmentId);

        /// <summary>Live view of one exam: attempts, time left, answered count, suspicious activity, review state.</summary>
        [HttpGet("{assessmentId:int}/monitor")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult> Monitor(int assessmentId)
        {
            if (!await _tenant.OwnsAssessmentAsync(assessmentId)) return AssessmentNotFound();
            var data = await _monitor!.MonitorAsync(assessmentId, HttpContext.RequestAborted);
            return data == null ? AssessmentNotFound() : Ok(data);
        }

        /// <summary>Everything recorded during one attempt, in order.</summary>
        [HttpGet("attempts/{attemptId:int}/timeline")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult> AttemptTimeline(int attemptId)
        {
            if (!await OwnsAttemptAsync(attemptId)) return NotFound(new { Message = "Attempt not found." });
            return Ok(await _monitor!.TimelineAsync(attemptId, HttpContext.RequestAborted));
        }

        /// <summary>Flag an attempt (with a note) or clear it after review. Nothing is decided automatically.</summary>
        [HttpPost("attempts/{attemptId:int}/review")]
        [HasPermission("Assessments", "edit")]
        public async Task<IActionResult> ReviewAttempt(int attemptId, [FromBody] ExamReviewInput input)
        {
            if (!await OwnsAttemptAsync(attemptId)) return NotFound(new { Message = "Attempt not found." });
            try
            {
                return Ok(await _monitor!.ReviewAsync(attemptId, input, Reviewer, HttpContext.RequestAborted));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { Message = ex.Message });
            }
        }

        /// <summary>The institute's exam report: attempts, completion, timer/violation submits and review counts per exam.</summary>
        [HttpGet("exam-security/report")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult> ExamSecurityReport([FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null)
        {
            if (_tenant.OrganizationId is not int orgId) return Forbid();
            return Ok(await _monitor!.ReportAsync(orgId, from, to, HttpContext.RequestAborted));
        }

        public class ExamSecuritySettingsInput
        {
            public int? MaxAttempts { get; set; }
            public bool ShuffleQuestions { get; set; }
            public bool ShuffleOptions { get; set; }
            public int SuspiciousThreshold { get; set; } = 5;
            public int? AutoSubmitAfterViolations { get; set; }
        }

        /// <summary>Exam security settings for one assessment (apply to attempts started afterwards).</summary>
        [HttpPut("{assessmentId:int}/security")]
        [HasPermission("Assessments", "edit")]
        public async Task<IActionResult> UpdateExamSecurity(int assessmentId, [FromBody] ExamSecuritySettingsInput input)
        {
            if (!await _tenant.OwnsAssessmentAsync(assessmentId)) return AssessmentNotFound();
            var errors = new Dictionary<string, string>();
            if (input.MaxAttempts is int m && (m < 1 || m > 20)) errors["maxAttempts"] = "Use 1 to 20, or leave empty for no limit.";
            if (input.SuspiciousThreshold < 1 || input.SuspiciousThreshold > 100) errors["suspiciousThreshold"] = "Use 1 to 100.";
            if (input.AutoSubmitAfterViolations is int v && (v < 1 || v > 200)) errors["autoSubmitAfterViolations"] = "Use 1 to 200, or leave empty to never auto-submit.";
            if (errors.Count > 0) return BadRequest(new { Message = "Please check the highlighted fields.", Errors = errors });
            var assessment = await _db!.Assessments.FirstOrDefaultAsync(a => a.AssessmentId == assessmentId, HttpContext.RequestAborted);
            if (assessment == null) return AssessmentNotFound();
            assessment.MaxAttempts = input.MaxAttempts;
            assessment.ShuffleQuestions = input.ShuffleQuestions;
            assessment.ShuffleOptions = input.ShuffleOptions;
            assessment.SuspiciousThreshold = input.SuspiciousThreshold;
            assessment.AutoSubmitAfterViolations = input.AutoSubmitAfterViolations;
            assessment.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(HttpContext.RequestAborted);
            return Ok(new { assessment.AssessmentId, assessment.MaxAttempts, assessment.ShuffleQuestions, assessment.ShuffleOptions, assessment.SuspiciousThreshold, assessment.AutoSubmitAfterViolations });
        }

        [HttpGet("{assessmentId:int}/security")]
        [HasPermission("Assessments", "view")]
        public async Task<IActionResult> GetExamSecurity(int assessmentId)
        {
            if (!await _tenant.OwnsAssessmentAsync(assessmentId)) return AssessmentNotFound();
            var a = await _db!.Assessments.AsNoTracking().FirstOrDefaultAsync(x => x.AssessmentId == assessmentId, HttpContext.RequestAborted);
            return a == null ? AssessmentNotFound() : Ok(new { a.AssessmentId, a.MaxAttempts, a.ShuffleQuestions, a.ShuffleOptions, a.SuspiciousThreshold, a.AutoSubmitAfterViolations });
        }
    }
}