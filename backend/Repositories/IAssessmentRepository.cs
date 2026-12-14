using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories.Interfaces
{
    public interface IAssessmentRepository
    {
        Task<List<Assessment>> GetAllAsync();

        /// <summary>Per assessment: students who submitted at least once, and students who passed at least once.</summary>
        Task<Dictionary<int, (int Attempted, int Passed)>> GetAttemptStatsAsync(IReadOnlyCollection<int> assessmentIds);

        Task<Assessment?> GetByIdAsync(
            int assessmentId);

        Task AddAsync(
            Assessment assessment);

        Task UpdateAsync(
            Assessment assessment);

        Task DeleteAsync(
            Assessment assessment);

        Task<bool> ExistsAsync(
            int assessmentId);

        Task<int> SaveChangesAsync();

        Task AddQuestionsAsync(
            IEnumerable<AssessmentQuestion> questions);
    }
}