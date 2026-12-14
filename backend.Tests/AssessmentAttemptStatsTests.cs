using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Assessment list "Attempted" / "Passed": students, not attempts.</summary>
    public class AssessmentAttemptStatsTests
    {
        [Fact]
        public async Task Counts_students_once_and_ignores_unfinished_attempts()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            await using var db = new ApplicationDbContext(options);
            db.StudentAssessments.AddRange(
                new StudentAssessment { AssessmentId = 1, StudentId = 10, Status = "Submitted", Result = "Fail" },
                new StudentAssessment { AssessmentId = 1, StudentId = 10, Status = "Submitted", Result = "Pass" },   // retake passed
                new StudentAssessment { AssessmentId = 1, StudentId = 11, Status = "Submitted", Result = "Fail" },
                new StudentAssessment { AssessmentId = 1, StudentId = 12, Status = "InProgress", Result = "Pending" }, // not finished
                new StudentAssessment { AssessmentId = 2, StudentId = 10, Status = "Submitted", Result = "Pass" });
            await db.SaveChangesAsync();

            var stats = await new AssessmentRepository(db).GetAttemptStatsAsync(new[] { 1, 2, 3 });

            Assert.Equal((2, 1), stats[1]);
            Assert.Equal((1, 1), stats[2]);
            Assert.False(stats.ContainsKey(3));
        }
    }
}
