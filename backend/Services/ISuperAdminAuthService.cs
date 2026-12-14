using TalentSphereAPI.DTOs.SuperAdmin;

namespace TalentSphereAPI.Services.Interfaces
{
    public interface ISuperAdminAuthService
    {
        /// <summary>Password step. Throws SuperAdminAuthException on failure.</summary>
        Task<SuperAdminLoginResultDto> LoginAsync(SuperAdminLoginDto dto, CancellationToken ct = default);

        /// <summary>Authenticator-code step, for the admin named in the challenge token.</summary>
        Task<SuperAdminLoginResultDto> VerifyMfaAsync(int superAdminId, string code, CancellationToken ct = default);

        /// <summary>Starts authenticator setup (new secret, not yet active).</summary>
        Task<SuperAdminMfaSetupDto> BeginMfaSetupAsync(int superAdminId, CancellationToken ct = default);

        /// <summary>Confirms the first code; turns two-step sign-in on and returns a full token.</summary>
        Task<SuperAdminLoginResultDto> EnableMfaAsync(int superAdminId, string code, CancellationToken ct = default);
    }
}
