using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Interfaces
{
    public interface IJwtService
    {
        string GenerateToken(
     int userId,
     string email,
     string role,
     int? organizationId = null,
     int? studentId = null);

        /// <summary>Phase 7I: a student token bound to one active session.</summary>
        string GenerateStudentToken(int userId, string email, int? organizationId, int? studentId, string sessionId);

        /// <summary>HRMS Phase 1 (D8): a staff token carrying the staff session id. Fakes fall back to a plain token.</summary>
        string GenerateStaffToken(int userId, string email, string role, int? organizationId, string sessionId) =>
            GenerateToken(userId, email, role, organizationId);

        string GenerateSuperAdminToken(
            SuperAdmin superAdmin,
            string scope = SuperAdminPolicies.ScopeFull);

        string GenerateSuperAdminMfaChallengeToken(SuperAdmin superAdmin);
    }
}