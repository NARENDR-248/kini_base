using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models.Interview;

namespace TalentSphereAPI.Data.Seed
{
    /// <summary>
    /// Adds the starter platform questions (OrganizationId NULL) to InterviewQuestionBank.
    /// Runs at startup only when InterviewCoach:SeedQuestionBank is true. Insert-only and idempotent:
    /// a platform question whose text already exists is skipped, and existing rows (including ones an
    /// administrator has edited or deactivated) are never changed or deleted.
    /// </summary>
    public static class InterviewQuestionBankSeeder
    {
        public const string Setting = "InterviewCoach:SeedQuestionBank";

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        public static bool IsEnabled(IConfiguration configuration) => configuration.GetValue<bool>(Setting);

        /// <returns>The number of questions added.</returns>
        public static async Task<int> SeedAsync(ApplicationDbContext db, DateTime utcNow, CancellationToken ct = default)
        {
            var existing = (await db.InterviewQuestionBank.AsNoTracking()
                    .Where(q => q.OrganizationId == null)
                    .Select(q => q.QuestionText)
                    .ToListAsync(ct))
                .Select(Normalize)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var added = InterviewQuestionBankSeed.Questions
                .Where(q => existing.Add(Normalize(q.QuestionText)))
                .Select(q => ToEntity(q, utcNow))
                .ToList();
            if (added.Count == 0) return 0;

            db.InterviewQuestionBank.AddRange(added);
            await db.SaveChangesAsync(ct);
            return added.Count;
        }

        public static InterviewQuestionBank ToEntity(InterviewSeedQuestion q, DateTime utcNow) => new()
        {
            OrganizationId = null,
            Mode = q.Mode,
            JobRolesJson = JsonSerializer.Serialize(q.JobRoles, Json),
            Technology = q.Technology,
            Category = q.Category,
            Difficulty = q.Difficulty,
            QuestionText = q.QuestionText,
            ExpectedConceptsJson = JsonSerializer.Serialize(q.ExpectedConcepts, Json),
            RubricJson = JsonSerializer.Serialize(q.Rubric, Json),
            ReferenceExplanation = q.ReferenceExplanation,
            FollowUpGuidance = q.FollowUpGuidance,
            Version = InterviewQuestionBankSeed.ContentVersion,
            IsActive = true,
            CreatedAt = utcNow,
            UpdatedAt = utcNow,
        };

        private static string Normalize(string text) => string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
