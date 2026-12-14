using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories
{
    /// <summary>
    /// The one business definition of "the students in a batch", shared by every batch count and
    /// the batch roster (api/StudentBatch/{batchId}/students): distinct, non-deleted students of the
    /// organization with an active StudentEnrollment in the batch. Assigning and removing students
    /// maintains StudentEnrollments, so a count read here moves with the roster.
    /// Students.BatchId only records one batch per student and is not used for counting.
    /// </summary>
    public static class BatchStudentCounts
    {
        public static IQueryable<StudentEnrollment> ActiveEnrollments(
            ApplicationDbContext context, int organizationId) =>
            context.StudentEnrollments.Where(e =>
                e.OrganizationId == organizationId &&
                e.IsActive &&
                !e.Student.IsDeleted &&
                e.Student.OrganizationId == organizationId);

        /// <summary>Distinct students per batch, for the given batches. Batches with none map to 0.</summary>
        public static async Task<Dictionary<int, int>> PerBatchAsync(
            ApplicationDbContext context, int organizationId, IReadOnlyCollection<int> batchIds)
        {
            var counts = batchIds.Distinct().ToDictionary(id => id, _ => 0);
            if (counts.Count == 0) return counts;

            var pairs = await ActiveEnrollments(context, organizationId)
                .Where(e => batchIds.Contains(e.BatchId))
                .Select(e => new { e.BatchId, e.StudentId })
                .Distinct()
                .ToListAsync();

            foreach (var group in pairs.GroupBy(p => p.BatchId))
                counts[group.Key] = group.Count();
            return counts;
        }

        /// <summary>
        /// Distinct students across all the given batches: a student in two of them counts once.
        /// Takes the unpaged batch query, so the total never depends on the page being shown.
        /// </summary>
        public static Task<int> AcrossBatchesAsync(
            ApplicationDbContext context, int organizationId, IQueryable<int> batchIds) =>
            ActiveEnrollments(context, organizationId)
                .Where(e => batchIds.Contains(e.BatchId))
                .Select(e => e.StudentId)
                .Distinct()
                .CountAsync();
    }
}
