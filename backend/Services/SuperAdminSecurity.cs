using System.Security.Cryptography;
using System.Text;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services
{
    /// <summary>Authorization names for Super Admin endpoints.</summary>
    public static class SuperAdminPolicies
    {
        /// <summary>Signed in AND past two-step verification. Every Super Admin data API uses this.</summary>
        public const string FullAccess = "SuperAdminFullAccess";

        /// <summary>Claim on Super Admin tokens: "full", or "mfa_setup" until an authenticator is set up.</summary>
        public const string ScopeClaim = "sa_scope";
        public const string ScopeFull = "full";
        public const string ScopeMfaSetup = "mfa_setup";

        /// <summary>Role of the short-lived token between password and authenticator code.</summary>
        public const string MfaChallengeRole = "SuperAdminMfaChallenge";
    }

    /// <summary>
    /// RFC 6238 time-based one-time codes (what Google Authenticator, Microsoft
    /// Authenticator, Authy etc. show): HMAC-SHA1, 30-second steps, 6 digits.
    /// </summary>
    public static class Totp
    {
        public const int StepSeconds = 30;
        public const int Digits = 6;

        public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(20);

        public static long CurrentStep(DateTimeOffset now) => now.ToUnixTimeSeconds() / StepSeconds;

        public static string Code(byte[] secret, long step)
        {
            Span<byte> counter = stackalloc byte[8];
            for (var i = 7; i >= 0; i--) { counter[i] = (byte)(step & 0xff); step >>= 8; }
            var hash = HMACSHA1.HashData(secret, counter);
            var offset = hash[^1] & 0x0f;
            var binary = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
            return (binary % 1_000_000).ToString("D6");
        }

        /// <summary>
        /// Accepts the current step or one either side (clock drift), never a step
        /// at or before <paramref name="lastUsedStep"/> (no replay). Returns the matched step.
        /// </summary>
        public static long? Verify(byte[] secret, string? code, DateTimeOffset now, long? lastUsedStep)
        {
            var digits = new string((code ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digits.Length != Digits) return null;

            var current = CurrentStep(now);
            for (var step = current - 1; step <= current + 1; step++)
            {
                if (lastUsedStep.HasValue && step <= lastUsedStep.Value) continue;
                if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(secret, step)), Encoding.ASCII.GetBytes(digits)))
                    return step;
            }
            return null;
        }

        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

        public static string ToBase32(byte[] data)
        {
            var sb = new StringBuilder();
            int buffer = 0, bits = 0;
            foreach (var b in data)
            {
                buffer = (buffer << 8) | b; bits += 8;
                while (bits >= 5) { sb.Append(Base32Alphabet[(buffer >> (bits - 5)) & 31]); bits -= 5; }
            }
            if (bits > 0) sb.Append(Base32Alphabet[(buffer << (5 - bits)) & 31]);
            return sb.ToString();
        }

        /// <summary>The otpauth:// link an authenticator app reads from a QR code.</summary>
        public static string OtpAuthUri(string issuer, string account, byte[] secret) =>
            $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(account)}" +
            $"?secret={ToBase32(secret)}&issuer={Uri.EscapeDataString(issuer)}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }

    /// <summary>
    /// Encrypts authenticator secrets with AES-GCM. Key: SuperAdmin:MfaEncryptionKey
    /// (base64, 32 bytes) when set, otherwise derived from Jwt:Key with HKDF.
    /// Changing that key makes existing authenticator setups unreadable (admins set up again).
    /// </summary>
    public interface IMfaSecretProtector
    {
        string Protect(byte[] secret);
        byte[]? Unprotect(string? protectedValue);
    }

    public class MfaSecretProtector : IMfaSecretProtector
    {
        private readonly byte[] _key;

        public MfaSecretProtector(IConfiguration configuration)
        {
            var configured = configuration["SuperAdmin:MfaEncryptionKey"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                _key = Convert.FromBase64String(configured);
                if (_key.Length != 32) throw new InvalidOperationException("SuperAdmin:MfaEncryptionKey must be 32 bytes (base64).");
            }
            else
            {
                var jwtKey = configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
                _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(jwtKey), 32,
                    info: Encoding.UTF8.GetBytes("kini-superadmin-mfa-v1"));
            }
        }

        public string Protect(byte[] secret)
        {
            var nonce = RandomNumberGenerator.GetBytes(12);
            var cipher = new byte[secret.Length];
            var tag = new byte[16];
            using var aes = new AesGcm(_key, 16);
            aes.Encrypt(nonce, secret, cipher, tag);
            return "v1:" + Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray());
        }

        public byte[]? Unprotect(string? protectedValue)
        {
            if (string.IsNullOrEmpty(protectedValue) || !protectedValue.StartsWith("v1:")) return null;
            try
            {
                var raw = Convert.FromBase64String(protectedValue[3..]);
                if (raw.Length < 29) return null;
                var plain = new byte[raw.Length - 28];
                using var aes = new AesGcm(_key, 16);
                aes.Decrypt(raw.AsSpan(0, 12), raw.AsSpan(28), raw.AsSpan(12, 16), plain);
                return plain;
            }
            catch (Exception ex) when (ex is FormatException or CryptographicException)
            {
                return null;
            }
        }
    }

    public interface IPlatformAuditLogger
    {
        /// <summary>Adds an entry to the context; the caller's SaveChanges stores it with its own change.</summary>
        void Add(string action, int? actorId, string? actorEmail = null, string? details = null,
            string? targetType = null, string? targetId = null, string actorType = "SuperAdmin");
    }

    public class PlatformAuditLogger : IPlatformAuditLogger
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _http;

        public PlatformAuditLogger(ApplicationDbContext context, IHttpContextAccessor http)
        {
            _context = context;
            _http = http;
        }

        public void Add(string action, int? actorId, string? actorEmail = null, string? details = null,
            string? targetType = null, string? targetId = null, string actorType = "SuperAdmin")
        {
            _context.PlatformAuditLogs.Add(new PlatformAuditLog
            {
                Action = action,
                ActorType = actorType,
                ActorId = actorId,
                ActorEmail = Truncate(actorEmail, 256),
                Details = Truncate(details, 1000),
                TargetType = targetType,
                TargetId = targetId,
                IpAddress = Truncate(_http.HttpContext?.Connection.RemoteIpAddress?.ToString(), 64),
                CreatedAt = DateTime.UtcNow
            });
        }

        private static string? Truncate(string? value, int max) =>
            value == null ? null : value.Length <= max ? value : value[..max];
    }
}
