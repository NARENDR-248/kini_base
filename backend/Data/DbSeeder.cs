using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Data
{
    public static class DbSeeder
    {
        public const string EmailSetting = "SuperAdmin:Email";
        public const string InitialPasswordSetting = "SuperAdmin:InitialPassword";

        /// <summary>
        /// Creates the first Super Admin only when none exists AND both
        /// SuperAdmin:Email and SuperAdmin:InitialPassword are configured
        /// (user secrets or environment variables, never source code).
        /// Existing Super Admin accounts are never changed.
        /// </summary>
        public static async Task SeedSuperAdminAsync(ApplicationDbContext context, IConfiguration configuration, ILogger logger)
        {
            if (await context.SuperAdmins.AnyAsync())
                return;

            var email = configuration[EmailSetting]?.Trim();
            var password = configuration[InitialPasswordSetting];

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "No Super Admin account exists. Set {EmailSetting} and {PasswordSetting} (user secrets or environment) and restart to create one.",
                    EmailSetting, InitialPasswordSetting);
                return;
            }

            if (password.Length < 12)
            {
                logger.LogWarning("{PasswordSetting} must be at least 12 characters; Super Admin not created.", InitialPasswordSetting);
                return;
            }

            context.SuperAdmins.Add(new SuperAdmin
            {
                Email = email,
                PasswordHash = new PasswordHasher<object>().HashPassword(new object(), password),
                IsActive = true
            });

            await context.SaveChangesAsync();
            logger.LogInformation("Initial Super Admin account created from configuration. Remove {PasswordSetting} now.", InitialPasswordSetting);
        }
    }
}
