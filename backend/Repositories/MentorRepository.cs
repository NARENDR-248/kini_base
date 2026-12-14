using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Mentor;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Repositories
{
    public class MentorRepository : IMentorRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantContext _tenantContext;

        public MentorRepository(
            ApplicationDbContext context,
            ITenantContext tenantContext)
        {
            _context = context;
            _tenantContext = tenantContext;
        }

        private int OrganizationId =>
            _tenantContext.OrganizationId;

        // =====================================================
        // GET ALL MENTORS
        // =====================================================

        public async Task<(
            IEnumerable<MentorListDto> Mentors,
            int TotalCount)> GetAllAsync(
                MentorQueryParameters query,
                int? onlyMentorId = null)
        {
            var organizationId =
                OrganizationId;

            var mentors = _context.Mentors
                .AsNoTracking()
                .Where(x =>
                    x.OrganizationId == organizationId &&
                    !x.IsDeleted &&
                    (onlyMentorId == null || x.MentorId == onlyMentorId))
                .Include(x => x.Courses)
                .Include(x => x.Batches)
                .AsQueryable();

            // Search
            if (!string.IsNullOrWhiteSpace(query.Search))
            {
                mentors = mentors.Where(x =>
                    x.FirstName.Contains(query.Search) ||
                    x.LastName.Contains(query.Search) ||
                    x.Email.Contains(query.Search));
            }

            // Status
            if (query.Status.HasValue)
            {
                mentors = mentors.Where(x =>
                    x.Status == query.Status.Value);
            }

            var total =
                await mentors.CountAsync();

            var data =
                await mentors
                    .OrderBy(x => x.MentorId)
                    .Skip(
                        (query.PageNumber - 1) *
                        query.PageSize)
                    .Take(query.PageSize)
                    .Select(x => new MentorListDto
                    {
                        MentorId =
                            x.MentorId,

                        MentorName =
                            x.FirstName + " " +
                            x.LastName,

                        Courses =
                            string.Join(
                                ", ",
                                x.Courses
                                    .Where(c =>
                                        c.OrganizationId ==
                                        organizationId)
                                    .Select(c =>
                                        c.CourseName)),

                        Batches =
                            string.Join(
                                ", ",
                                x.Batches
                                    .Where(b =>
                                        b.OrganizationId ==
                                        organizationId)
                                    .Select(b =>
                                        b.BatchName)),

                        LiveClasses = 0,

                        RecordedClasses = 0,

                        Attendance = 0,

                        Status =
                            x.Status
                    })
                    .ToListAsync();

            return (data, total);
        }

        // =====================================================
        // GET MENTOR BY ID
        // =====================================================

        public async Task<MentorDto?> GetByIdAsync(
            int mentorId)
        {
            var organizationId =
                OrganizationId;

            var mentor =
                await _context.Mentors
                    .AsNoTracking()
                    .Include(x => x.Courses)
                    .Include(x => x.Batches)
                    .FirstOrDefaultAsync(x =>
                        x.MentorId == mentorId &&
                        x.OrganizationId ==
                            organizationId &&
                        !x.IsDeleted);

            if (mentor == null)
                return null;

            return new MentorDto
            {
                MentorId =
                    mentor.MentorId,

                FirstName =
                    mentor.FirstName,

                LastName =
                    mentor.LastName,

                Email =
                    mentor.Email,

                Phone =
                    mentor.Phone,

                Status =
                    mentor.Status,

                CourseIds =
                    mentor.Courses
                        .Where(x =>
                            x.OrganizationId ==
                            organizationId)
                        .Select(x =>
                            x.CourseId)
                        .ToList(),

                BatchIds =
                    mentor.Batches
                        .Where(x =>
                            x.OrganizationId ==
                            organizationId)
                        .Select(x =>
                            x.BatchId)
                        .ToList()
            };
        }

        // =====================================================
        // CREATE MENTOR
        // =====================================================

        // HRMS Phase 0 (B3): the legacy "insert a Mentors row only" create was removed. It wrote EmployeeId = 0
        // (no Employees row, which the foreign key rejects) and left the mentor unable to use attendance, leave
        // or teaching features. MentorService.CreateAsync now uses the common employee workflow, which creates
        // the linked Users, Employees and Mentors rows together.

        // =====================================================
        // UPDATE MENTOR
        // =====================================================

        public async Task<bool> UpdateAsync(
    int mentorId,
    UpdateMentorDto dto)
        {
            var organizationId = OrganizationId;

            // =====================================================
            // FIND MENTOR
            // =====================================================

            var mentor = await _context.Mentors
                .FirstOrDefaultAsync(x =>
                    x.MentorId == mentorId &&
                    x.OrganizationId == organizationId &&
                    !x.IsDeleted);

            if (mentor == null)
                return false;

            // =====================================================
            // CHECK DUPLICATE EMAIL
            // =====================================================

            var emailExists = await _context.Mentors
                .AnyAsync(x =>
                    x.MentorId != mentorId &&
                    x.OrganizationId == organizationId &&
                    x.Email == dto.Email &&
                    !x.IsDeleted);

            if (emailExists)
            {
                throw new Exception(
                    "Another mentor with this email already exists in your organization.");
            }

            // =====================================================
            // UPDATE MENTOR DETAILS
            // =====================================================

            mentor.FirstName = dto.FirstName;
            mentor.LastName = dto.LastName;
            mentor.Email = dto.Email;
            mentor.Phone = dto.Phone;
            mentor.Status = dto.Status;

            // =====================================================
            // HRMS Phase 0 (B3, B4): keep the linked employee and login in step, found through the
            // Mentors.EmployeeId -> Employees.UserId link (never by email, which may be what is changing).
            // Saved in the same SaveChanges as the mentor, so all three change together or not at all.
            // =====================================================

            var employee = await _context.Employees
                .FirstOrDefaultAsync(e =>
                    e.EmployeeId == mentor.EmployeeId &&
                    e.OrganizationId == organizationId &&
                    !e.IsDeleted);

            if (employee != null)
            {
                var email = dto.Email.Trim();

                if (await _context.Employees.AnyAsync(e =>
                        e.EmployeeId != employee.EmployeeId &&
                        e.OrganizationId == organizationId &&
                        e.Email == email &&
                        !e.IsDeleted))
                {
                    throw new Exception(
                        "Another employee with this email already exists in your organization.");
                }

                if (employee.UserId.HasValue &&
                    await _context.Users.AnyAsync(u =>
                        u.UserId != employee.UserId.Value &&
                        u.Email == email &&
                        !u.IsDeleted))
                {
                    throw new Exception(
                        "This email is already used by another account.");
                }

                employee.FirstName = dto.FirstName;
                employee.LastName = dto.LastName;
                employee.Email = email;
                employee.Phone = dto.Phone;

                // Turning a mentor off deactivates the employee; turning them back on reactivates. A resigned
                // employee stays resigned unless reactivated here explicitly.
                if (!dto.Status)
                    employee.Status = TalentSphereAPI.Services.Staff.StaffStatus.Inactive;
                else if (TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(employee.Status))
                    employee.Status = TalentSphereAPI.Services.Staff.StaffStatus.Active;
                else
                    employee.Status = TalentSphereAPI.Services.Staff.StaffStatus.NormalizeOrActive(employee.Status);

                if (employee.UserId.HasValue)
                {
                    var login = await _context.Users
                        .FirstOrDefaultAsync(u => u.UserId == employee.UserId.Value && !u.IsDeleted);

                    if (login != null)
                    {
                        login.FirstName = dto.FirstName;
                        login.LastName = dto.LastName;
                        login.Email = email;
                        login.Phone = dto.Phone;
                    }
                }
            }

            // =====================================================
            // REMOVE CURRENT COURSE ALLOCATIONS
            // =====================================================

            var currentlyAssignedCourses =
                await _context.Courses
                    .Where(c =>
                        c.OrganizationId == organizationId &&
                        EF.Property<int?>(
                            c,
                            "MentorId") == mentorId)
                    .ToListAsync();

            foreach (var course in currentlyAssignedCourses)
            {
                _context.Entry(course)
                    .Property<int?>("MentorId")
                    .CurrentValue = null;
            }

            // =====================================================
            // ASSIGN NEW COURSES
            // =====================================================

            var selectedCourseIds =
                dto.CourseIds
                    .Distinct()
                    .ToList();

            if (selectedCourseIds.Any())
            {
                var selectedCourses =
                    await _context.Courses
                        .Where(c =>
                            selectedCourseIds.Contains(c.CourseId) &&
                            c.OrganizationId == organizationId &&
                            c.Status)
                        .ToListAsync();

                // Make sure every requested course exists
                // in the mentor's organization.
                if (selectedCourses.Count !=
                    selectedCourseIds.Count)
                {
                    var foundIds =
                        selectedCourses
                            .Select(c => c.CourseId)
                            .ToHashSet();

                    var invalidIds =
                        selectedCourseIds
                            .Where(id => !foundIds.Contains(id))
                            .ToList();

                    throw new Exception(
                        $"The following course(s) do not belong to your organization or are inactive: {string.Join(", ", invalidIds)}");
                }

                foreach (var course in selectedCourses)
                {
                    _context.Entry(course)
                        .Property<int?>("MentorId")
                        .CurrentValue = mentorId;
                }
            }

            // =====================================================
            // SAVE
            // =====================================================

            await _context.SaveChangesAsync();

            return true;
        }
        // =====================================================
        // DELETE MENTOR
        // =====================================================

        public async Task<bool> DeleteAsync(
            int mentorId)
        {
            var organizationId =
                OrganizationId;

            var mentor =
                await _context.Mentors
                    .FirstOrDefaultAsync(x =>
                        x.MentorId == mentorId &&
                        x.OrganizationId ==
                            organizationId &&
                        !x.IsDeleted);

            if (mentor == null)
                return false;

            mentor.IsDeleted =
                true;

            mentor.DeletedOn =
                DateTime.UtcNow;

            mentor.DeletedBy =
                "OrganizationAdmin";

            // HRMS Phase 0 (B4): a removed mentor's employee record is deactivated (kept, never deleted, so
            // attendance and teaching history stay intact) and the login stops working.
            var employee = await _context.Employees
                .FirstOrDefaultAsync(e =>
                    e.EmployeeId == mentor.EmployeeId &&
                    e.OrganizationId == organizationId &&
                    !e.IsDeleted);

            if (employee != null)
                employee.Status = TalentSphereAPI.Services.Staff.StaffStatus.Inactive;

            await _context.SaveChangesAsync();

            return true;
        }
        // =====================================================
        // HRMS Phase 0: identity through the employee link
        // =====================================================

        /// <summary>The MentorId of the mentor whose employee record belongs to this login, in this organization.</summary>
        public async Task<int?> GetMentorIdForUserAsync(int userId)
        {
            var organizationId = OrganizationId;

            // Employees created before Users were linked have no UserId; like EmployeeProfileIdentityService,
            // fall back to the login's email for those rows only.
            var email = await _context.Users.AsNoTracking()
                .Where(u => u.UserId == userId && u.OrganizationId == organizationId && !u.IsDeleted)
                .Select(u => u.Email)
                .FirstOrDefaultAsync();

            return await (
                from m in _context.Mentors.AsNoTracking()
                join e in _context.Employees.AsNoTracking() on m.EmployeeId equals e.EmployeeId
                where (e.UserId == userId || (e.UserId == null && email != null && e.Email == email)) &&
                      m.OrganizationId == organizationId &&
                      e.OrganizationId == organizationId &&
                      !m.IsDeleted && !e.IsDeleted
                orderby e.UserId == userId descending
                select (int?)m.MentorId)
                .FirstOrDefaultAsync();
        }

        /// <summary>The login (UserId) linked to a mentor through its employee record.</summary>
        public async Task<int?> GetUserIdForMentorAsync(int mentorId)
        {
            var organizationId = OrganizationId;

            return await (
                from m in _context.Mentors.AsNoTracking()
                join e in _context.Employees.AsNoTracking() on m.EmployeeId equals e.EmployeeId
                where m.MentorId == mentorId &&
                      m.OrganizationId == organizationId &&
                      e.OrganizationId == organizationId
                select e.UserId)
                .FirstOrDefaultAsync();
        }

        // =====================================================
        // GET MENTOR ID BY EMAIL
        // =====================================================

        public async Task<int?> GetIdByEmailAsync(
            string email)
        {
            var organizationId =
                OrganizationId;

            return await _context.Mentors
                .Where(x =>
                    x.OrganizationId == organizationId &&
                    x.Email == email &&
                    !x.IsDeleted)
                .Select(x =>
                    (int?)x.MentorId)
                .FirstOrDefaultAsync();
        }
    }
}