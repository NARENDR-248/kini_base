using TalentSphereAPI.DTOs.StudentAssessment;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories.Interfaces;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.DTOs.Organization;

namespace TalentSphereAPI.Services
{
    public class StudentAssessmentService
        : IStudentAssessmentService
    {
        private readonly IStudentAssessmentRepository _repository;
        private readonly TalentSphereAPI.Services.Assessments.IExamAttemptService _examAttempts;

        public StudentAssessmentService(
            IStudentAssessmentRepository repository,
            TalentSphereAPI.Services.Assessments.IExamAttemptService examAttempts)
        {
            _examAttempts = examAttempts;
            _repository = repository;
        }

        // =========================================================
        // AVAILABLE ASSESSMENTS
        // =========================================================

        public async Task<List<AvailableAssessmentDto>>
            GetAvailableAssessmentsAsync(
                int studentId)
        {
            if (studentId <= 0)
            {
                throw new ArgumentException(
                    "Invalid student.");
            }

            var assessments =
                await _repository
                    .GetAvailableAssessmentsAsync(
                        studentId);

            var result =
                new List<AvailableAssessmentDto>();

            foreach (var assessment in assessments)
            {
                var latestAttempt =
                    await _repository
                        .GetLatestByStudentAndAssessmentAsync(
                            studentId,
                            assessment.AssessmentId);

                var attemptCount =
                    await _repository
                        .GetAttemptCountAsync(
                            studentId,
                            assessment.AssessmentId);

                var alreadyStarted =
                    latestAttempt != null;

                var alreadySubmitted =
                    latestAttempt != null &&
                    string.Equals(
                        latestAttempt.Status,
                        "Submitted",
                        StringComparison.OrdinalIgnoreCase);

                string? latestResult =
                    alreadySubmitted
                        ? latestAttempt!.Result
                        : null;

                var canRetake =
                    alreadySubmitted &&
                    string.Equals(
                        latestAttempt!.Result,
                        "Fail",
                        StringComparison.OrdinalIgnoreCase);

                result.Add(
                    new AvailableAssessmentDto
                    {
                        AssessmentId =
                            assessment.AssessmentId,

                        Title =
                            assessment.Title,

                        Description =
                            assessment.Description
                            ?? string.Empty,

                        CourseName =
                            assessment.Course?.CourseName
                            ?? string.Empty,

                        BatchName =
                            assessment.Batch?.BatchName
                            ?? string.Empty,

                        TotalMarks =
                            assessment.TotalMarks,

                        PassingMarks =
                            assessment.PassingMarks,

                        DurationMinutes =
                            assessment.DurationMinutes,

                        AssessmentType =
                            assessment.AssessmentType,

                        StartDate =
                            assessment.StartDate,

                        EndDate =
                            assessment.EndDate,

                        Status =
                            assessment.Status,

                        AlreadyStarted =
                            alreadyStarted,

                        AlreadySubmitted =
                            alreadySubmitted,

                        LatestResult =
                            latestResult,

                        CanRetake =
                            canRetake,

                        AttemptNumber =
                            attemptCount,

                        StudentAssessmentId =
                            latestAttempt?
                                .StudentAssessmentId
                    });
            }

            return result;
        }
        // =========================================================
        // ORGANIZATION - STUDENT ASSESSMENT PERFORMANCE
        // =========================================================

        public async Task<StudentAssessmentPerformanceDto?>
            GetStudentAssessmentPerformanceAsync(
                int studentId)
        {
            if (studentId <= 0)
            {
                return null;
            }

            var attempts =
                await _repository
                    .GetAssessmentAttemptsForOrganizationAsync(
                        studentId);

            if (attempts == null ||
                attempts.Count == 0)
            {
                var student =
                    await _repository
                        .GetStudentByIdAsync(studentId);

                if (student == null)
                {
                    return null;
                }

                var assignedCount =
                    await _repository
                        .GetAssignedAssessmentCountForOrganizationAsync(
                            studentId);

                return new StudentAssessmentPerformanceDto
                {
                    StudentId =
                        student.StudentId,

                    StudentName =
                        $"{student.FirstName} {student.LastName}"
                            .Trim(),

                    Email =
                        student.Email,

                    CourseName =
                        student.Course?.CourseName
                        ?? string.Empty,

                    BatchName =
                        student.Batch?.BatchName
                        ?? string.Empty,

                    TotalAssessmentsAssigned =
                        assignedCount,

                    AssessmentsTaken =
                        0,

                    TotalAttempts =
                        0,

                    CompletedAttempts =
                        0,

                    InProgressAttempts =
                        0,

                    PassedAssessments =
                        0,

                    FailedAssessments =
                        0,

                    AveragePercentage =
                        0
                };
            }

            var firstAttempt =
                attempts.First();

            var studentInfo =
                firstAttempt.Student;

            var assignedAssessments =
                await _repository
                    .GetAssignedAssessmentCountForOrganizationAsync(
                        studentId);

            // ---------------------------------------------------------
            // ATTEMPT NUMBER
            // ---------------------------------------------------------

            var attemptNumbers =
    attempts
        .GroupBy(x => x.AssessmentId)
        .SelectMany(group =>
            group
                .OrderBy(x => x.StartedAt)
                .Select((x, index) => new
                {
                    x.StudentAssessmentId,
                    AttemptNumber = index + 1
                }))
        .ToDictionary(
            x => x.StudentAssessmentId,
            x => x.AttemptNumber);
            // ---------------------------------------------------------
            // ONLY SUBMITTED ATTEMPTS ARE COUNTED AS "TAKEN"
            // ---------------------------------------------------------

            var submittedAttempts =
                attempts
                    .Where(x =>
                        string.Equals(
                            x.Status,
                            "Submitted",
                            StringComparison.OrdinalIgnoreCase))
                    .ToList();

            var assessmentsTaken =
                submittedAttempts
                    .Select(x => x.AssessmentId)
                    .Distinct()
                    .Count();

            var passedAssessments =
                submittedAttempts
                    .Count(x =>
                        string.Equals(
                            x.Result,
                            "Pass",
                            StringComparison.OrdinalIgnoreCase));

            var failedAssessments =
                submittedAttempts
                    .Count(x =>
                        string.Equals(
                            x.Result,
                            "Fail",
                            StringComparison.OrdinalIgnoreCase));

            var averagePercentage =
                submittedAttempts.Count == 0
                    ? 0
                    : Math.Round(
                        submittedAttempts
                            .Average(x => x.Percentage),
                        2);

            // ---------------------------------------------------------
            // RESULT LIST
            // ---------------------------------------------------------

            var results =
                attempts
                    .OrderByDescending(x => x.StartedAt)
                    .Select(x =>
                    {
                        var totalQuestions =
                            x.Assessment?.Questions?.Count ?? 0;

                        var correctAnswers =
                            x.Answers?.Count(a => a.IsCorrect)
                            ?? 0;

                        var wrongAnswers =
                            x.Answers?.Count(a => !a.IsCorrect)
                            ?? 0;

                        var attemptNumber =
                            attemptNumbers.TryGetValue(
                                x.StudentAssessmentId,
                                out var number)
                                ? number
                                : 1;
                        
                    

                        return new StudentAssessmentPerformanceItemDto
                        {
                            StudentAssessmentId =
                                x.StudentAssessmentId,

                            AssessmentId =
                                x.AssessmentId,

                            AssessmentTitle =
                                x.Assessment?.Title
                                ?? string.Empty,

                            CourseName =
                                x.Assessment?.Course?.CourseName
                                ?? string.Empty,

                            BatchName =
                                x.Assessment?.Batch?.BatchName
                                ?? string.Empty,

                            AttemptNumber =
                                attemptNumber,

                            StartedAt =
                                x.StartedAt,

                            SubmittedAt =
                                x.SubmittedAt,

                            Status =
                                x.Status,

                            Score =
                                x.Score,

                            TotalMarks =
                                x.Assessment?.TotalMarks ?? 0,

                            Percentage =
                                x.Percentage,

                            Result =
                                x.Result,

                            TotalQuestions =
                                totalQuestions,

                            CorrectAnswers =
                                correctAnswers,

                            WrongAnswers =
                                wrongAnswers
                        };
                    })
                    .ToList();

            return new StudentAssessmentPerformanceDto
            {
                StudentId =
                    studentInfo.StudentId,

                StudentName =
                    $"{studentInfo.FirstName} {studentInfo.LastName}"
                        .Trim(),

                Email =
                    studentInfo.Email,

                CourseName =
                    studentInfo.Course?.CourseName
                    ?? firstAttempt.Assessment?.Course?.CourseName
                    ?? string.Empty,

                BatchName =
                    studentInfo.Batch?.BatchName
                    ?? firstAttempt.Assessment?.Batch?.BatchName
                    ?? string.Empty,

                TotalAssessmentsAssigned =
                    assignedAssessments,

                AssessmentsTaken =
                    assessmentsTaken,

                TotalAttempts =
                    attempts.Count,

                CompletedAttempts =
                    submittedAttempts.Count,

                InProgressAttempts =
                    attempts.Count(x =>
                        !string.Equals(
                            x.Status,
                            "Submitted",
                            StringComparison.OrdinalIgnoreCase)),

                PassedAssessments =
                    passedAssessments,

                FailedAssessments =
                    failedAssessments,

                AveragePercentage =
                    averagePercentage,

                Results =
                    results
            };
        }
        // =========================================================
        // START / RETAKE
        // =========================================================

        // Phase 7J: starting, loading and submitting an attempt go through ExamAttemptService, which owns the
        // server clock, autosaved answers, the one-in-progress-attempt rule and late-answer handling.
        // (The previous versions graded answers sent after the deadline and scored expired attempts as zero.)

        public Task<int> StartAssessmentAsync(int studentId, StartAssessmentDto dto) =>
            _examAttempts.StartAsync(studentId, dto?.AssessmentId ?? 0, null);

        public Task<StudentAssessmentDto?> GetAssessmentAsync(int studentId, int studentAssessmentId) =>
            _examAttempts.LoadAsync(studentId, studentAssessmentId, null);

        public Task<AssessmentResultDto> SubmitAssessmentAsync(int studentId, SubmitAssessmentDto dto) =>
            _examAttempts.SubmitAsync(studentId, dto, null);

        // =========================================================
        // GET RESULT
        // =========================================================

        public async Task<AssessmentResultDto?>
            GetResultAsync(
                int studentId,
                int studentAssessmentId)
        {
            if (studentId <= 0 ||
                studentAssessmentId <= 0)
            {
                return null;
            }

            var studentAssessment =
                await _repository
                    .GetByIdAsync(
                        studentAssessmentId);

            if (studentAssessment == null)
            {
                return null;
            }

            // =====================================================
            // OWNERSHIP
            // =====================================================

            if (studentAssessment.StudentId !=
                studentId)
            {
                return null;
            }

            // =====================================================
            // MUST BE SUBMITTED
            // =====================================================

            if (!string.Equals(
                    studentAssessment.Status,
                    "Submitted",
                    StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var questions =
                await _repository
                    .GetQuestionsAsync(
                        studentAssessment.AssessmentId);

            // Same counting rules as ExamAttemptService.GradeAsync.
            var answered =
                studentAssessment.Answers
                    .Count(a => a.SelectedOptionId != null);

            var correct =
                studentAssessment.Answers
                    .Count(a => a.IsCorrect);

            return new AssessmentResultDto
            {
                StudentAssessmentId =
                    studentAssessment
                        .StudentAssessmentId,

                Score =
                    studentAssessment.Score,

                Percentage =
                    studentAssessment.Percentage,

                Result =
                    studentAssessment.Result,

                TotalQuestions =
                    questions.Count,

                CorrectAnswers =
                    correct,

                WrongAnswers =
                    answered - correct,

                AnsweredCount =
                    answered,

                SkippedCount =
                    Math.Max(0, questions.Count - answered),

                TotalMarks =
                    questions.Sum(q => q.Marks),

                PassingMarks =
                    studentAssessment.Assessment?.PassingMarks ?? 0,

                // SubmittedBy is "Student", "Timer" or "Violations" (null on attempts from before Phase 7J).
                WasAutoSubmitted =
                    studentAssessment.SubmittedBy != null &&
                    !string.Equals(
                        studentAssessment.SubmittedBy,
                        "Student",
                        StringComparison.OrdinalIgnoreCase)
            };
        }
        // =========================================================
        // ORGANIZATION - ALL STUDENTS ASSESSMENT RESULTS
        // =========================================================

        public async Task<AssessmentStudentResultsResponseDto?>
            GetAssessmentStudentResultsAsync(
                int assessmentId,
                string? search,
                int pageNumber,
                int pageSize)
        {
            if (assessmentId <= 0)
            {
                return null;
            }

            // ---------------------------------------------
            // NORMALIZE PAGINATION
            // ---------------------------------------------

            if (pageNumber <= 0)
            {
                pageNumber = 1;
            }

            if (pageSize <= 0)
            {
                pageSize = 10;
            }

            // Prevent extremely large requests
            if (pageSize > 100)
            {
                pageSize = 100;
            }

            // ---------------------------------------------
            // GET ASSESSMENT
            // ---------------------------------------------

            var assessment =
                await _repository
                    .GetAssessmentForOrganizationResultsAsync(
                        assessmentId);

            if (assessment == null)
            {
                return null;
            }

            // ---------------------------------------------
            // GET STUDENTS ASSIGNED TO THIS ASSESSMENT
            //
            // Assessment is assigned based on:
            // CourseId + BatchId
            // ---------------------------------------------

            var studentResult =
                await _repository
                    .GetStudentsForAssessmentResultsAsync(
                        assessment.CourseId,
                        assessment.BatchId,
                        search,
                        pageNumber,
                        pageSize);

            var students =
                studentResult.Students;

            var totalCount =
                studentResult.TotalCount;

            // ---------------------------------------------
            // GET ATTEMPTS FOR THESE STUDENTS
            // ---------------------------------------------

            var studentIds =
                students
                    .Select(s => s.StudentId)
                    .ToList();

            var attempts =
                await _repository
                    .GetAttemptsForAssessmentResultsAsync(
                        assessmentId,
                        studentIds);

            // ---------------------------------------------
            // GROUP ATTEMPTS BY STUDENT
            // ---------------------------------------------

            var attemptsByStudent =
                attempts
                    .GroupBy(a => a.StudentId)
                    .ToDictionary(
                        g => g.Key,
                        g => g
                            .OrderByDescending(a =>
                                a.SubmittedAt
                                ?? a.StartedAt)
                            .ToList());

            // ---------------------------------------------
            // BUILD RESULT
            // ---------------------------------------------

            var results =
                new List<AssessmentStudentResultDto>();

            foreach (var student in students)
            {
                attemptsByStudent.TryGetValue(
                    student.StudentId,
                    out var studentAttempts);

                studentAttempts ??=
                    new List<StudentAssessment>();

                // -----------------------------------------
                // NO ATTEMPT
                // -----------------------------------------

                if (studentAttempts.Count == 0)
                {
                    results.Add(
                        new AssessmentStudentResultDto
                        {
                            StudentId =
                                student.StudentId,

                            StudentName =
                                $"{student.FirstName} {student.LastName}"
                                    .Trim(),

                            Email =
                                student.Email,

                            Phone =
                                student.Phone,

                            AttemptedAt =
                                null,

                            Score =
                                null,

                            Percentage =
                                null,

                            Status =
                                "Unavailable",

                            Result =
                                null,

                            Attempts =
                                0,

                            StudentAssessmentId =
                                null
                        });

                    continue;
                }

                // -----------------------------------------
                // LATEST ATTEMPT
                // -----------------------------------------

                var latestAttempt =
                    studentAttempts.First();

                var status =
                    GetDisplayStatus(
                        latestAttempt);

                var isSubmitted =
                    string.Equals(
                        latestAttempt.Status,
                        "Submitted",
                        StringComparison.OrdinalIgnoreCase);

                results.Add(
                    new AssessmentStudentResultDto
                    {
                        StudentId =
                            student.StudentId,

                        StudentName =
                            $"{student.FirstName} {student.LastName}"
                                .Trim(),

                        Email =
                            student.Email,

                        Phone =
                            student.Phone,

                        AttemptedAt =
                            latestAttempt.SubmittedAt
                            ?? latestAttempt.StartedAt,

                        Score =
                            isSubmitted
                                ? latestAttempt.Score
                                : null,

                        Percentage =
                            isSubmitted
                                ? latestAttempt.Percentage
                                : null,

                        Status =
                            status,

                        Result =
                            isSubmitted
                                ? latestAttempt.Result
                                : null,

                        Attempts =
                            studentAttempts.Count,

                        StudentAssessmentId =
                            latestAttempt.StudentAssessmentId
                    });
            }

            // ---------------------------------------------
            // TOTAL PAGES
            // ---------------------------------------------

            var totalPages =
                totalCount == 0
                    ? 0
                    : (int)Math.Ceiling(
                        totalCount /
                        (double)pageSize);

            // ---------------------------------------------
            // RESPONSE
            // ---------------------------------------------

            return new AssessmentStudentResultsResponseDto
            {
                AssessmentId =
                    assessment.AssessmentId,

                AssessmentTitle =
                    assessment.Title,

                CourseName =
                    assessment.Course?.CourseName
                    ?? string.Empty,

                BatchName =
                    assessment.Batch?.BatchName
                    ?? string.Empty,

                TotalMarks =
                    assessment.TotalMarks,

                PassingMarks =
                    assessment.PassingMarks,

                TotalStudents =
                    totalCount,

                PageNumber =
                    pageNumber,

                PageSize =
                    pageSize,

                TotalPages =
                    totalPages,

                Students =
                    results
            };
        }


        // =========================================================
        // DISPLAY STATUS
        // =========================================================

        private static string GetDisplayStatus(
            StudentAssessment attempt)
        {
            if (string.Equals(
                    attempt.Status,
                    "InProgress",
                    StringComparison.OrdinalIgnoreCase))
            {
                return "In Progress";
            }

            if (string.Equals(
                    attempt.Status,
                    "Submitted",
                    StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(
                        attempt.Result,
                        "Pass",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return "Passed";
                }

                if (string.Equals(
                        attempt.Result,
                        "Fail",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return "Failed";
                }

                return "Submitted";
            }

            return "Unavailable";
        }
    }
}