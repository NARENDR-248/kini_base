using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;

namespace TalentSphereAPI.Authorization
{
    /// <summary>
    /// "Does this record belong to the caller's organization?" for records whose
    /// organization is only reachable through a parent (team → department,
    /// goal → owner employee, assessment → course, attendance → student, …).
    /// The organization always comes from the caller's token (Caller.OrganizationId),
    /// never from the request. Callers without an organization (Super Admin, anonymous)
    /// own nothing here: platform access goes through the Super Admin APIs.
    /// Used by controllers only; background jobs that work across organizations
    /// (e.g. the Zoom attendance processor) are deliberately unaffected.
    /// </summary>
    public interface ITenantGuard
    {
        int? OrganizationId { get; }

        Task<bool> OwnsDepartmentAsync(int departmentId, CancellationToken ct = default);
        Task<bool> OwnsEmployeeAsync(int employeeId, CancellationToken ct = default);
        Task<bool> OwnsTeamAsync(int teamId, CancellationToken ct = default);
        Task<bool> OwnsGoalAsync(int goalId, CancellationToken ct = default);
        Task<bool> OwnsCourseAsync(int courseId, CancellationToken ct = default);
        Task<bool> OwnsBatchAsync(int batchId, CancellationToken ct = default);
        Task<bool> OwnsAssessmentAsync(int assessmentId, CancellationToken ct = default);
        Task<bool> OwnsLiveClassAsync(int liveClassId, CancellationToken ct = default);
        Task<bool> OwnsStudentAsync(int studentId, CancellationToken ct = default);
        Task<bool> OwnsAttendanceAsync(int attendanceId, CancellationToken ct = default);
        Task<bool> OwnsRoleAsync(int roleId, CancellationToken ct = default);
        Task<bool> OwnsCompetencyAsync(int competencyId, CancellationToken ct = default);

        Task<HashSet<int>> DepartmentIdsAsync(CancellationToken ct = default);
        Task<HashSet<int>> EmployeeIdsAsync(CancellationToken ct = default);
        Task<HashSet<int>> CourseIdsAsync(CancellationToken ct = default);
        Task<HashSet<int>> AssessmentIdsAsync(CancellationToken ct = default);
    }

    public class TenantGuard : ITenantGuard
    {
        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _http;

        public TenantGuard(ApplicationDbContext db, IHttpContextAccessor http)
        {
            _db = db;
            _http = http;
        }

        public int? OrganizationId
        {
            get
            {
                var user = _http.HttpContext?.User;
                if (user?.Identity?.IsAuthenticated != true || Caller.IsSuperAdmin(user)) return null;
                return Caller.OrganizationId(user);
            }
        }

        private Task<bool> No() => Task.FromResult(false);

        public Task<bool> OwnsRoleAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Roles.AsNoTracking().AnyAsync(r => r.RoleId == id && r.OrganizationId == org, ct) : No();

        public Task<bool> OwnsCompetencyAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Competencies.AsNoTracking().AnyAsync(c => c.CompetencyId == id && c.OrganizationId == org, ct) : No();

        public Task<bool> OwnsDepartmentAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Departments.AsNoTracking().AnyAsync(d => d.DepartmentId == id && d.OrganizationId == org, ct) : No();

        public Task<bool> OwnsEmployeeAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeId == id && e.OrganizationId == org, ct) : No();

        public Task<bool> OwnsTeamAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org
                ? _db.Teams.AsNoTracking().AnyAsync(t => t.TeamId == id && _db.Departments.Any(d => d.DepartmentId == t.DepartmentId && d.OrganizationId == org), ct)
                : No();

        public Task<bool> OwnsGoalAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org
                ? _db.Goals.AsNoTracking().AnyAsync(g => g.GoalId == id && _db.Employees.Any(e => e.EmployeeId == g.OwnerId && e.OrganizationId == org), ct)
                : No();

        public Task<bool> OwnsCourseAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Courses.AsNoTracking().AnyAsync(c => c.CourseId == id && c.OrganizationId == org, ct) : No();

        public Task<bool> OwnsBatchAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Batches.AsNoTracking().AnyAsync(b => b.BatchId == id && b.OrganizationId == org, ct) : No();

        public Task<bool> OwnsAssessmentAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org
                ? _db.Assessments.AsNoTracking().AnyAsync(a => a.AssessmentId == id && _db.Courses.Any(c => c.CourseId == a.CourseId && c.OrganizationId == org), ct)
                : No();

        public Task<bool> OwnsLiveClassAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org
                ? _db.LiveClasses.AsNoTracking().AnyAsync(l => l.LiveClassId == id && _db.Batches.Any(b => b.BatchId == l.BatchId && b.OrganizationId == org), ct)
                : No();

        public Task<bool> OwnsStudentAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org ? _db.Students.AsNoTracking().AnyAsync(s => s.StudentId == id && s.OrganizationId == org, ct) : No();

        public Task<bool> OwnsAttendanceAsync(int id, CancellationToken ct = default) =>
            OrganizationId is int org
                ? _db.Attendances.AsNoTracking().AnyAsync(a => a.AttendanceId == id && _db.Students.Any(s => s.StudentId == a.StudentId && s.OrganizationId == org), ct)
                : No();

        public async Task<HashSet<int>> DepartmentIdsAsync(CancellationToken ct = default) =>
            OrganizationId is int org
                ? (await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org).Select(d => d.DepartmentId).ToListAsync(ct)).ToHashSet()
                : new HashSet<int>();

        public async Task<HashSet<int>> EmployeeIdsAsync(CancellationToken ct = default) =>
            OrganizationId is int org
                ? (await _db.Employees.AsNoTracking().Where(e => e.OrganizationId == org).Select(e => e.EmployeeId).ToListAsync(ct)).ToHashSet()
                : new HashSet<int>();

        public async Task<HashSet<int>> CourseIdsAsync(CancellationToken ct = default) =>
            OrganizationId is int org
                ? (await _db.Courses.AsNoTracking().Where(c => c.OrganizationId == org).Select(c => c.CourseId).ToListAsync(ct)).ToHashSet()
                : new HashSet<int>();
    
        public async Task<HashSet<int>> AssessmentIdsAsync(CancellationToken ct = default) =>
            OrganizationId is int org
                ? (await _db.Assessments.AsNoTracking()
                    .Where(a => _db.Courses.Any(c => c.CourseId == a.CourseId && c.OrganizationId == org))
                    .Select(a => a.AssessmentId).ToListAsync(ct)).ToHashSet()
                : new HashSet<int>();
    }
}
