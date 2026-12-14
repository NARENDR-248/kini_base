
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Services
{
    public class JwtService : IJwtService
    {
        private readonly IConfiguration _configuration;

        public JwtService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public const string SuperAdminRole = "SuperAdmin";

        public string GenerateToken(
            int userId,
            string email,
            string role,
            int? organizationId = null,
            int? studentId = null)
        {
            // Only GenerateSuperAdminToken (the SuperAdmins-table login) may issue
            // this role; an ordinary account must never be able to obtain it.
            if ((role ?? string.Empty).Trim().StartsWith(SuperAdminRole, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("This account cannot sign in here.");

            return CreateToken(userId, email, role, organizationId, studentId);
        }

        /// <summary>Claim carrying a student's session id (Phase 7I); checked on every student request.</summary>
        public const string SessionClaim = "sid";

        /// <summary>
        /// A student's token: the same claims as <see cref="GenerateToken"/> plus the session id that
        /// StudentSessionService made active. Only student sign-ins use this.
        /// </summary>
        public string GenerateStudentToken(int userId, string email, int? organizationId, int? studentId, string sessionId) =>
            CreateToken(userId, email, "Student", organizationId, studentId, new[] { new Claim(SessionClaim, sessionId) });

        /// <summary>HRMS Phase 1 (D8): a staff (HR, Mentor) token with the staff session id that StaffSessionService recorded.</summary>
        public string GenerateStaffToken(int userId, string email, string role, int? organizationId, string sessionId)
        {
            if ((role ?? string.Empty).Trim().StartsWith(SuperAdminRole, StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException("This account cannot sign in here.");
            return CreateToken(userId, email, role!, organizationId, null, new[] { new Claim(SessionClaim, sessionId) });
        }

        private string CreateToken(
            int userId,
            string email,
            string role,
            int? organizationId,
            int? studentId,
            IEnumerable<Claim>? extraClaims = null,
            TimeSpan? lifetime = null)
        {
            var key =
                _configuration.GetValue<string>("Jwt:Key")
                ?? throw new Exception(
                    "JWT Key not found.");

            var issuer =
                _configuration.GetValue<string>("Jwt:Issuer")
                ?? throw new Exception(
                    "JWT Issuer not found.");

            var audience =
                _configuration.GetValue<string>("Jwt:Audience")
                ?? throw new Exception(
                    "JWT Audience not found.");

            var duration =
                _configuration.GetValue<int>(
                    "Jwt:DurationInMinutes");

            var claims = new List<Claim>
            {
                // ==========================================
                // USER ID
                // ==========================================
                //
                // This remains User.UserId.
                // Employee/Admin/etc. continue using this.
                //
                new Claim(
                    ClaimTypes.NameIdentifier,
                    userId.ToString()),

                // ==========================================
                // EMAIL
                // ==========================================

                new Claim(
                    ClaimTypes.Email,
                    email ?? string.Empty),

                // ==========================================
                // ROLE
                // ==========================================

                new Claim(
                    ClaimTypes.Role,
                    role ?? string.Empty),

                // ==========================================
                // JWT ID
                // ==========================================

                new Claim(
                    JwtRegisteredClaimNames.Jti,
                    Guid.NewGuid().ToString())
            };

            // ==========================================
            // STUDENT ID
            // ==========================================
            //
            // Only added when the logged-in account
            // has a Student profile.
            //
            // Example:
            // UserId    = 15
            // StudentId = 5
            //
            // ==========================================

            if (studentId.HasValue &&
                studentId.Value > 0)
            {
                claims.Add(
                    new Claim(
                        "StudentId",
                        studentId.Value.ToString()));
            }

            // ==========================================
            // ORGANIZATION
            // ==========================================

            if (organizationId.HasValue &&
                organizationId.Value > 0)
            {
                claims.Add(
                    new Claim(
                        "OrganizationId",
                        organizationId.Value.ToString()));
            }

            if (extraClaims != null)
                claims.AddRange(extraClaims);

            // ==========================================
            // SECURITY KEY
            // ==========================================

            var securityKey =
                new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(key));

            var credentials =
                new SigningCredentials(
                    securityKey,
                    SecurityAlgorithms.HmacSha256);

            // ==========================================
            // CREATE TOKEN
            // ==========================================

            var token =
                new JwtSecurityToken(
                    issuer: issuer,
                    audience: audience,
                    claims: claims,
                    expires: lifetime.HasValue
                        ? DateTime.UtcNow.Add(lifetime.Value)
                        : DateTime.UtcNow.AddMinutes(duration),
                    signingCredentials: credentials);

            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }

        // ==========================================
        // SUPER ADMIN TOKEN
        // ==========================================

        /// <param name="scope">SuperAdminPolicies.ScopeFull, or ScopeMfaSetup until an authenticator is set up.</param>
        public string GenerateSuperAdminToken(
            SuperAdmin superAdmin,
            string scope = SuperAdminPolicies.ScopeFull)
        {
            return CreateToken(
                superAdmin.SuperAdminId,
                superAdmin.Email,
                SuperAdminRole,
                null,
                null,
                new[] { new Claim(SuperAdminPolicies.ScopeClaim, scope) });
        }

        /// <summary>5-minute token between the password and the authenticator code.</summary>
        public string GenerateSuperAdminMfaChallengeToken(SuperAdmin superAdmin)
        {
            return CreateToken(
                superAdmin.SuperAdminId,
                superAdmin.Email,
                SuperAdminPolicies.MfaChallengeRole,
                null,
                null,
                null,
                TimeSpan.FromMinutes(5));
        }
    }
}

