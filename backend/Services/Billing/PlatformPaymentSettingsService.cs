using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    public class PlatformPaymentSettingsInputDto
    {
        public string OwnerName { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string? BusinessAddress { get; set; }
        public string? GstNumber { get; set; }
        public string? UpiId { get; set; }
        public string? BankName { get; set; }
        public string? AccountHolderName { get; set; }
        /// <summary>Full number only when changing it; empty keeps the stored one. Never returned.</summary>
        public string? AccountNumber { get; set; }
        public bool RemoveAccountNumber { get; set; }
        public string? Ifsc { get; set; }
        public bool ShowBankDetails { get; set; }
        public string? Instructions { get; set; }
        public string? Currency { get; set; }
        public string? InvoicePrefix { get; set; }
        public bool TaxEnabled { get; set; }
        public string? TaxLabel { get; set; }
        public decimal TaxPercent { get; set; }
    }

    /// <summary>Super Admin view: the account number is masked (last 4 digits only).</summary>
    public class PlatformPaymentSettingsDto
    {
        public bool Configured { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public string BusinessName { get; set; } = string.Empty;
        public string? BusinessAddress { get; set; }
        public string? GstNumber { get; set; }
        public string? UpiId { get; set; }
        public bool HasQrCode { get; set; }
        public string? BankName { get; set; }
        public string? AccountHolderName { get; set; }
        public string? AccountNumberMasked { get; set; }
        public string? Ifsc { get; set; }
        public bool ShowBankDetails { get; set; }
        public string? Instructions { get; set; }
        public string Currency { get; set; } = "INR";
        public string InvoicePrefix { get; set; } = "KINI";
        public int NextInvoiceSequence { get; set; } = 1;
        public bool TaxEnabled { get; set; }
        public string? TaxLabel { get; set; }
        public decimal TaxPercent { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    /// <summary>Only what a payer needs at checkout.</summary>
    public class CheckoutPaymentDetailsDto
    {
        public string BusinessName { get; set; } = string.Empty;
        public string? UpiId { get; set; }
        public bool HasQrCode { get; set; }
        public string? Instructions { get; set; }
        public string? BankName { get; set; }
        public string? AccountHolderName { get; set; }
        public string? AccountNumberLast4 { get; set; }
        public string? Ifsc { get; set; }
    }

    public interface IPlatformPaymentSettingsService
    {
        Task<PlatformPaymentSetting?> LoadAsync(CancellationToken ct = default);
        Task<PlatformPaymentSettingsDto> GetAsync(CancellationToken ct = default);
        Task<CheckoutPaymentDetailsDto?> GetCheckoutDetailsAsync(CancellationToken ct = default);
        Task<PlatformPaymentSettingsDto> UpdateAsync(PlatformPaymentSettingsInputDto dto, int superAdminId, CancellationToken ct = default);
        Task SetQrCodeAsync(IFormFile? file, int superAdminId, CancellationToken ct = default);
        Task<(Stream Content, string ContentType)?> OpenQrCodeAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Kini EduHub's own payment details for subscription payments (single row, Id = 1).
    /// Never an institute's UPI (OrganizationPaymentSettings is for student course fees).
    /// </summary>
    public class PlatformPaymentSettingsService : IPlatformPaymentSettingsService
    {
        public const int SettingsId = 1;
        private const string QrCategory = "platform-payment";
        private const long MaxQrBytes = 2 * 1024 * 1024;
        private static readonly Regex UpiPattern = new(@"^[a-zA-Z0-9.\-_]{2,256}@[a-zA-Z]{2,64}$", RegexOptions.Compiled);
        private static readonly Regex IfscPattern = new("^[A-Z]{4}0[A-Z0-9]{6}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger _audit;
        private readonly IPlatformSecretProtector _protector;
        private readonly IPrivateFileStorage _storage;
        private readonly TimeProvider _clock;

        public PlatformPaymentSettingsService(ApplicationDbContext db, IPlatformAuditLogger audit, IPlatformSecretProtector protector,
            IPrivateFileStorage storage, TimeProvider? clock = null)
        {
            _db = db;
            _audit = audit;
            _protector = protector;
            _storage = storage;
            _clock = clock ?? TimeProvider.System;
        }

        public Task<PlatformPaymentSetting?> LoadAsync(CancellationToken ct = default) =>
            _db.PlatformPaymentSettings.FirstOrDefaultAsync(s => s.Id == SettingsId, ct);

        public async Task<PlatformPaymentSettingsDto> GetAsync(CancellationToken ct = default)
        {
            var s = await _db.PlatformPaymentSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == SettingsId, ct);
            if (s == null) return new PlatformPaymentSettingsDto { Configured = false };
            return new PlatformPaymentSettingsDto
            {
                Configured = true, OwnerName = s.OwnerName, BusinessName = s.BusinessName, BusinessAddress = s.BusinessAddress, GstNumber = s.GstNumber,
                UpiId = s.UpiId, HasQrCode = !string.IsNullOrEmpty(s.QrCodePath), BankName = s.BankName, AccountHolderName = s.AccountHolderName,
                AccountNumberMasked = s.AccountNumberLast4 == null ? null : $"•••• {s.AccountNumberLast4}", Ifsc = s.Ifsc,
                ShowBankDetails = s.ShowBankDetails, Instructions = s.Instructions, Currency = s.Currency, InvoicePrefix = s.InvoicePrefix,
                NextInvoiceSequence = s.NextInvoiceSequence, TaxEnabled = s.TaxEnabled, TaxLabel = s.TaxLabel, TaxPercent = s.TaxPercent,
                UpdatedAt = s.UpdatedAt,
            };
        }

        public async Task<CheckoutPaymentDetailsDto?> GetCheckoutDetailsAsync(CancellationToken ct = default)
        {
            var s = await _db.PlatformPaymentSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == SettingsId, ct);
            if (s == null || (string.IsNullOrEmpty(s.UpiId) && string.IsNullOrEmpty(s.QrCodePath))) return null;
            return new CheckoutPaymentDetailsDto
            {
                BusinessName = s.BusinessName, UpiId = s.UpiId, HasQrCode = !string.IsNullOrEmpty(s.QrCodePath), Instructions = s.Instructions,
                BankName = s.ShowBankDetails ? s.BankName : null, AccountHolderName = s.ShowBankDetails ? s.AccountHolderName : null,
                AccountNumberLast4 = s.ShowBankDetails ? s.AccountNumberLast4 : null, Ifsc = s.ShowBankDetails ? s.Ifsc : null,
            };
        }

        public async Task<PlatformPaymentSettingsDto> UpdateAsync(PlatformPaymentSettingsInputDto dto, int superAdminId, CancellationToken ct = default)
        {
            var errors = new Dictionary<string, string>();
            string? T(string? v, int max) { var t = v?.Trim(); return string.IsNullOrEmpty(t) ? null : t.Length > max ? t[..max] : t; }

            var owner = T(dto.OwnerName, 150);
            var business = T(dto.BusinessName, 200);
            var upi = T(dto.UpiId, 150);
            var ifsc = T(dto.Ifsc, 11)?.ToUpperInvariant();
            var account = new string((dto.AccountNumber ?? string.Empty).Where(char.IsDigit).ToArray());
            var prefix = (T(dto.InvoicePrefix, 10) ?? "KINI").ToUpperInvariant();
            var currency = (T(dto.Currency, 3) ?? "INR").ToUpperInvariant();
            var gst = T(dto.GstNumber, 20)?.ToUpperInvariant();

            if (owner == null || owner.Length < 2) errors["ownerName"] = "Enter the application owner's name.";
            if (business == null || business.Length < 2) errors["businessName"] = "Enter the business name shown on invoices.";
            if (upi != null && !UpiPattern.IsMatch(upi)) errors["upiId"] = "Enter a valid UPI ID, e.g. kini@okhdfcbank.";
            if (ifsc != null && !IfscPattern.IsMatch(ifsc)) errors["ifsc"] = "Enter a valid 11-character IFSC code.";
            if (!string.IsNullOrWhiteSpace(dto.AccountNumber) && account.Length is < 6 or > 20) errors["accountNumber"] = "Enter a valid account number (6–20 digits).";
            if (!Regex.IsMatch(prefix, "^[A-Z0-9]{2,10}$")) errors["invoicePrefix"] = "Use 2–10 capital letters or numbers.";
            if (!Regex.IsMatch(currency, "^[A-Z]{3}$")) errors["currency"] = "Use a 3-letter currency code such as INR.";
            if (gst != null && gst.Length != 15) errors["gstNumber"] = "A GST number has 15 characters.";
            if (dto.TaxEnabled && (dto.TaxPercent <= 0 || dto.TaxPercent > 50)) errors["taxPercent"] = "Enter a tax rate above 0 and at most 50%.";
            if (dto.TaxEnabled && string.IsNullOrWhiteSpace(dto.TaxLabel)) errors["taxLabel"] = "Enter the tax label printed on invoices, e.g. GST.";
            if ((dto.Instructions?.Length ?? 0) > 2000) errors["instructions"] = "Keep the instructions under 2000 characters.";
            if (errors.Count > 0)
                throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var s = await LoadAsync(ct);
            var isNew = s == null;
            s ??= new PlatformPaymentSetting { Id = SettingsId, NextInvoiceSequence = 1 };
            var changed = new List<string>();
            void Set<T2>(string name, T2 oldValue, T2 newValue, Action<T2> apply)
            {
                if (!EqualityComparer<T2>.Default.Equals(oldValue, newValue)) { changed.Add(name); apply(newValue); }
            }

            Set("owner name", s.OwnerName, owner!, v => s.OwnerName = v);
            Set("business name", s.BusinessName, business!, v => s.BusinessName = v);
            Set("business address", s.BusinessAddress, T(dto.BusinessAddress, 500), v => s.BusinessAddress = v);
            Set("GST number", s.GstNumber, gst, v => s.GstNumber = v);
            Set("UPI ID", s.UpiId, upi, v => s.UpiId = v);
            Set("bank name", s.BankName, T(dto.BankName, 150), v => s.BankName = v);
            Set("account holder", s.AccountHolderName, T(dto.AccountHolderName, 150), v => s.AccountHolderName = v);
            Set("IFSC", s.Ifsc, ifsc, v => s.Ifsc = v);
            Set("show bank details", s.ShowBankDetails, dto.ShowBankDetails, v => s.ShowBankDetails = v);
            Set("instructions", s.Instructions, T(dto.Instructions, 2000), v => s.Instructions = v);
            Set("currency", s.Currency, currency, v => s.Currency = v);
            Set("invoice prefix", s.InvoicePrefix, prefix, v => s.InvoicePrefix = v);
            Set("tax enabled", s.TaxEnabled, dto.TaxEnabled, v => s.TaxEnabled = v);
            Set("tax label", s.TaxLabel, dto.TaxEnabled ? T(dto.TaxLabel, 30) : null, v => s.TaxLabel = v);
            Set("tax rate", s.TaxPercent, dto.TaxEnabled ? Math.Round(dto.TaxPercent, 2) : 0m, v => s.TaxPercent = v);
            if (dto.RemoveAccountNumber && s.AccountNumberProtected != null)
            {
                s.AccountNumberProtected = null;
                s.AccountNumberLast4 = null;
                changed.Add("account number removed");
            }
            else if (account.Length > 0)
            {
                s.AccountNumberProtected = _protector.Protect(account);
                s.AccountNumberLast4 = account[^4..];
                changed.Add("account number");
            }

            if (changed.Count == 0 && !isNew)
                return await GetAsync(ct);

            s.UpdatedBy = superAdminId;
            s.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
            s.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            if (isNew) _db.PlatformPaymentSettings.Add(s);
            // Names of changed settings only: never the account number or other values.
            _audit.Add("PaymentSettings.Updated", superAdminId, null, $"Changed: {string.Join(", ", changed)}", "PlatformPaymentSettings", SettingsId.ToString());
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new BillingException(409, "CONCURRENT_UPDATE", "The settings were changed by someone else. Reload and try again.");
            }
            return await GetAsync(ct);
        }

        public async Task SetQrCodeAsync(IFormFile? file, int superAdminId, CancellationToken ct = default)
        {
            var s = await LoadAsync(ct) ?? throw new BillingException(409, "SETTINGS_REQUIRED", "Save the payment settings before uploading the QR code.");
            if (file == null) throw BillingException.Invalid("file", "Please choose the UPI QR code image.");
            var (image, error) = await _storage.SaveImageAsync(file, QrCategory, 0, MaxQrBytes, ct);
            if (image == null) throw BillingException.Invalid("file", error ?? "Only JPG, PNG or WebP images are allowed.");

            var old = s.QrCodePath;
            s.QrCodePath = image.StoragePath;
            s.UpdatedBy = superAdminId;
            s.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
            s.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit.Add("PaymentSettings.Updated", superAdminId, null, "Changed: UPI QR code", "PlatformPaymentSettings", SettingsId.ToString());
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch
            {
                _storage.TryDelete(image.StoragePath);
                throw;
            }
            if (!string.IsNullOrEmpty(old) && old != s.QrCodePath) _storage.TryDelete(old);
        }

        public async Task<(Stream Content, string ContentType)?> OpenQrCodeAsync(CancellationToken ct = default)
        {
            var path = await _db.PlatformPaymentSettings.AsNoTracking().Where(x => x.Id == SettingsId).Select(x => x.QrCodePath).FirstOrDefaultAsync(ct);
            if (string.IsNullOrEmpty(path)) return null;
            var stream = _storage.OpenRead(path);
            if (stream == null) return null;
            var type = Path.GetExtension(path).ToLowerInvariant() switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
            return (stream, type);
        }
    }
}
