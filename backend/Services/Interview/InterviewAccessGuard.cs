using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>A request the Interview Coach can't complete; carries the HTTP status, a code and field errors.</summary>
    public class InterviewException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public IReadOnlyDictionary<string, string> Errors { get; }
        public object? Payload { get; }

        public InterviewException(int statusCode, string code, string message, IReadOnlyDictionary<string, string>? errors = null, object? payload = null)
            : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Errors = errors ?? new Dictionary<string, string>();
            Payload = payload;
        }
    }

    public sealed record InterviewStudent(int StudentId, int OrganizationId);
    public sealed record InterviewMentor(int MentorId, int OrganizationId);

    /// <summary>
    /// The one place that decides who may touch which interview data.
    /// Student: StudentId and OrganizationId from the token, checked against an existing, non-deleted student row.
    /// Mentor: the mentor linked to the signed-in user (Mentor → Employee.UserId) in the token's organization.
    /// A student is assigned to a mentor when Student.MentorId is that mentor or the student's batch mentor is.
    /// </summary>
    public interface IInterviewAccessGuard
    {
        Task<InterviewStudent> StudentAsync(ClaimsPrincipal user, CancellationToken ct = default);
        Task<InterviewMentor> MentorAsync(ClaimsPrincipal user, CancellationToken ct = default);
        Task<bool> IsAssignedAsync(InterviewMentor mentor, int studentId, CancellationToken ct = default);
        IQueryable<Models.Student> AssignedStudents(InterviewMentor mentor);
    }

    public class InterviewAccessGuard : IInterviewAccessGuard
    {
        private readonly ApplicationDbContext _db;

        public InterviewAccessGuard(ApplicationDbContext db) => _db = db;

        private static int Claim(ClaimsPrincipal user, string type) =>
            int.TryParse(user.FindFirstValue(type), out var v) && v > 0 ? v : 0;

        public async Task<InterviewStudent> StudentAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            var studentId = Claim(user, "StudentId");
            var orgId = Claim(user, "OrganizationId");
            if (!user.IsInRole("Student") || studentId == 0 || orgId == 0)
                throw new InterviewException(403, "STUDENT_IDENTITY_MISSING", "Sign in with a student account to use the Interview Coach.");
            var exists = await _db.Students.AsNoTracking()
                .AnyAsync(s => s.StudentId == studentId && s.OrganizationId == orgId && !s.IsDeleted, ct);
            if (!exists)
                throw new InterviewException(403, "STUDENT_NOT_FOUND", "Your student account was not found for this institute.");
            return new InterviewStudent(studentId, orgId);
        }

        public async Task<InterviewMentor> MentorAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            var userId = Claim(user, ClaimTypes.NameIdentifier);
            var orgId = Claim(user, "OrganizationId");
            if (!user.IsInRole("Mentor") || userId == 0 || orgId == 0)
                throw new InterviewException(403, "MENTOR_IDENTITY_MISSING", "Sign in with a mentor account to review interviews.");
            var mentorId = await (
                from m in _db.Mentors.AsNoTracking()
                join e in _db.Employees.AsNoTracking() on m.EmployeeId equals e.EmployeeId
                where e.UserId == userId && m.OrganizationId == orgId && e.OrganizationId == orgId && !m.IsDeleted && !e.IsDeleted
                select (int?)m.MentorId).FirstOrDefaultAsync(ct);
            if (mentorId == null)
                throw new InterviewException(403, "MENTOR_NOT_FOUND", "Your account is not linked to a mentor in this institute.");
            return new InterviewMentor(mentorId.Value, orgId);
        }

        public IQueryable<Models.Student> AssignedStudents(InterviewMentor mentor) =>
            _db.Students.AsNoTracking().Where(s =>
                s.OrganizationId == mentor.OrganizationId && !s.IsDeleted &&
                (s.MentorId == mentor.MentorId || s.Batch.MentorId == mentor.MentorId));

        public Task<bool> IsAssignedAsync(InterviewMentor mentor, int studentId, CancellationToken ct = default) =>
            AssignedStudents(mentor).AnyAsync(s => s.StudentId == studentId, ct);
    }
}
