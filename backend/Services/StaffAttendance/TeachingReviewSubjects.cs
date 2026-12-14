using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;

namespace TalentSphereAPI.Services.StaffAttendance
{
    public enum TeachingReviewKind { Session, Correction, WorkLog }

    /// <summary>Whose teaching record a review decision is about, and the day it belongs to.</summary>
    public sealed record TeachingReviewSubject(int MentorId, int? MentorEmployeeId, DateOnly Date);

    /// <summary>
    /// Looks up the mentor and day behind a teaching-review decision, inside one institute, so a decision can be
    /// refused before it is made: nobody reviews their own teaching, and nothing in a locked month changes.
    /// </summary>
    public interface ITeachingReviewSubjects
    {
        Task<TeachingReviewSubject?> FindAsync(int organizationId, TeachingReviewKind kind, int id, CancellationToken ct = default);
    }

    public class TeachingReviewSubjects : ITeachingReviewSubjects
    {
        private readonly ApplicationDbContext _db;

        public TeachingReviewSubjects(ApplicationDbContext db) => _db = db;

        private sealed record Row(int MentorId, DateTime Date);

        public async Task<TeachingReviewSubject?> FindAsync(int organizationId, TeachingReviewKind kind, int id, CancellationToken ct = default)
        {
            Row? row = kind switch
            {
                TeachingReviewKind.Session => await (
                    from s in _db.ClassSessions.AsNoTracking()
                    join c in _db.LiveClasses.AsNoTracking() on s.LiveClassId equals c.LiveClassId
                    where s.ClassSessionId == id && s.OrganizationId == organizationId
                    select new Row(s.MentorId, c.ScheduledDate)).FirstOrDefaultAsync(ct),
                TeachingReviewKind.Correction => await (
                    from r in _db.ClassSessionCorrections.AsNoTracking()
                    join c in _db.LiveClasses.AsNoTracking() on r.LiveClassId equals c.LiveClassId
                    where r.ClassSessionCorrectionId == id && r.OrganizationId == organizationId
                    select new Row(r.MentorId, c.ScheduledDate)).FirstOrDefaultAsync(ct),
                _ => await _db.MentorWorkLogs.AsNoTracking()
                    .Where(w => w.MentorWorkLogId == id && w.OrganizationId == organizationId)
                    .Select(w => new Row(w.MentorId, w.WorkDate)).FirstOrDefaultAsync(ct),
            };
            if (row == null) return null;

            var employeeId = await _db.Mentors.AsNoTracking()
                .Where(m => m.MentorId == row.MentorId && m.OrganizationId == organizationId)
                .Select(m => (int?)m.EmployeeId)
                .FirstOrDefaultAsync(ct);
            return new TeachingReviewSubject(row.MentorId, employeeId, DateOnly.FromDateTime(row.Date));
        }
    }
}
