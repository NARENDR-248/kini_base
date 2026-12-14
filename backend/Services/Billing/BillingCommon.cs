using System.Security.Cryptography;
using System.Text;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    /// <summary>Error with an HTTP status, a stable code and optional field errors (same shape as the lifecycle API).</summary>
    public class BillingException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public Dictionary<string, string>? Errors { get; }

        public BillingException(int statusCode, string code, string message, Dictionary<string, string>? errors = null) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Errors = errors;
        }

        public static BillingException NotFound(string what) => new(404, "NOT_FOUND", $"{what} not found.");
        public static BillingException Invalid(string field, string message) =>
            new(400, "VALIDATION_ERROR", "Please check the highlighted fields.", new() { [field] = message });
    }

    public class SubscriptionBillingOptions
    {
        /// <summary>Days a checkout stays open for payment.</summary>
        public int CheckoutValidDays { get; set; } = 7;

        /// <summary>Days a guest applicant's checkout key keeps working (status page).</summary>
        public int CheckoutKeyValidDays { get; set; } = 30;

        public long MaxProofBytes { get; set; } = 5 * 1024 * 1024;

        /// <summary>Days before expiry when reminders go out (one per threshold, never repeated).</summary>
        public int[] ReminderDays { get; set; } = { 30, 15, 7, 3, 1 };

        /// <summary>"Expiring soon" indicator window.</summary>
        public int ExpiringSoonDays { get; set; } = 15;

        public int ExpiryJobIntervalMinutes { get; set; } = 60;
    }

    /// <summary>
    /// Encrypts platform bank details with AES-GCM. Key: PlatformBilling:EncryptionKey
    /// (base64, 32 bytes) when set, otherwise derived from Jwt:Key with HKDF (separate
    /// purpose from the MFA key). Only the last 4 digits are ever shown.
    /// </summary>
    public interface IPlatformSecretProtector
    {
        string Protect(string value);
        string? Unprotect(string? protectedValue);
    }

    public class PlatformSecretProtector : IPlatformSecretProtector
    {
        private readonly byte[] _key;

        public PlatformSecretProtector(IConfiguration configuration)
        {
            var configured = configuration["PlatformBilling:EncryptionKey"];
            if (!string.IsNullOrWhiteSpace(configured))
            {
                _key = Convert.FromBase64String(configured);
                if (_key.Length != 32) throw new InvalidOperationException("PlatformBilling:EncryptionKey must be 32 bytes (base64).");
            }
            else
            {
                var jwtKey = configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
                _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(jwtKey), 32,
                    info: Encoding.UTF8.GetBytes("kini-platform-billing-v1"));
            }
        }

        public string Protect(string value)
        {
            var plain = Encoding.UTF8.GetBytes(value);
            var nonce = RandomNumberGenerator.GetBytes(12);
            var cipher = new byte[plain.Length];
            var tag = new byte[16];
            using var aes = new AesGcm(_key, 16);
            aes.Encrypt(nonce, plain, cipher, tag);
            return "v1:" + Convert.ToBase64String(nonce.Concat(tag).Concat(cipher).ToArray());
        }

        public string? Unprotect(string? protectedValue)
        {
            if (string.IsNullOrEmpty(protectedValue) || !protectedValue.StartsWith("v1:")) return null;
            try
            {
                var raw = Convert.FromBase64String(protectedValue[3..]);
                var plain = new byte[raw.Length - 28];
                using var aes = new AesGcm(_key, 16);
                aes.Decrypt(raw[..12], raw[28..], raw[12..28], plain);
                return Encoding.UTF8.GetString(plain);
            }
            catch (CryptographicException)
            {
                return null;
            }
        }
    }

    /// <summary>A server-side price for a plan and billing cycle. Never taken from the browser.</summary>
    public sealed record PriceQuote(
        BillingCycle Cycle, int PeriodMonths, int TrialDays,
        decimal BaseAmount, decimal DiscountAmount, string? TaxLabel, decimal TaxPercent, decimal TaxAmount,
        decimal TotalAmount, string Currency);

    public static class BillingMath
    {
        public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>Price of one period. Tax only when it is switched on in Platform Payment Settings.</summary>
        public static PriceQuote Quote(SubscriptionPlan plan, BillingCycle cycle, PlatformPaymentSetting? settings)
        {
            if (cycle == BillingCycle.Trial)
                return new PriceQuote(cycle, 0, plan.TrialDays, 0, 0, null, 0, 0, 0, plan.Currency);

            var months = cycle == BillingCycle.Annual ? 12 : 1;
            var baseAmount = Money(cycle == BillingCycle.Annual
                ? (plan.AnnualPrice > 0 ? plan.AnnualPrice : plan.MonthlyPrice * 12)
                : plan.MonthlyPrice);
            var discount = Money(baseAmount * plan.DiscountPercent / 100m);
            var taxable = baseAmount - discount;
            var taxOn = settings?.TaxEnabled == true && settings.TaxPercent > 0;
            var taxPercent = taxOn ? settings!.TaxPercent : 0m;
            var tax = taxOn ? Money(taxable * taxPercent / 100m) : 0m;
            return new PriceQuote(cycle, months, 0, baseAmount, discount, taxOn ? settings!.TaxLabel : null, taxPercent, tax,
                taxable + tax, plan.Currency);
        }

        /// <summary>
        /// Decision D1: unused days of the current paid period, converted by value into
        /// days of the new plan. Never a refund, never negative.
        /// </summary>
        public static int CreditDays(Subscription current, decimal newPeriodNet, int newPeriodMonths, DateTime now)
        {
            if (current.Status is not (SubscriptionStatus.Active or SubscriptionStatus.GracePeriod) || current.ExpiryDate <= now || current.Price <= 0)
                return 0;
            var periodDays = (current.ExpiryDate - current.StartDate).TotalDays;
            if (periodDays <= 0 || newPeriodNet <= 0 || newPeriodMonths <= 0) return 0;

            var remainingDays = (current.ExpiryDate - now).TotalDays;
            var unusedValue = current.Price * (decimal)(remainingDays / periodDays);
            var newDailyRate = newPeriodNet / (newPeriodMonths * 30m);
            return (int)Math.Floor(unusedValue / newDailyRate);
        }

        public static int RemainingDays(DateTime expiry, DateTime now) =>
            expiry <= now ? 0 : (int)Math.Ceiling((expiry - now).TotalDays);
    }

    /// <summary>What the subscription really allows right now (the background job may lag behind).</summary>
    public enum EffectiveAccess { Full, Grace, Restricted }

    public static class SubscriptionRules
    {
        public static SubscriptionStatus EffectiveStatus(Subscription s, int graceDays, DateTime now)
        {
            if (s.Status is SubscriptionStatus.Active or SubscriptionStatus.Trial && s.ExpiryDate <= now)
                return s.Status == SubscriptionStatus.Active && graceDays > 0 && s.ExpiryDate.AddDays(graceDays) > now
                    ? SubscriptionStatus.GracePeriod
                    : SubscriptionStatus.Expired;
            if (s.Status == SubscriptionStatus.GracePeriod && (s.GraceEndsAt ?? s.ExpiryDate) <= now)
                return SubscriptionStatus.Expired;
            return s.Status;
        }

        /// <summary>Decision D3: expired (after grace), cancelled or suspended subscriptions make staff read-only.</summary>
        public static EffectiveAccess Access(SubscriptionStatus effective) => effective switch
        {
            SubscriptionStatus.Expired or SubscriptionStatus.Cancelled or SubscriptionStatus.Suspended => EffectiveAccess.Restricted,
            SubscriptionStatus.GracePeriod => EffectiveAccess.Grace,
            _ => EffectiveAccess.Full
        };
    }
}
