using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Services
{
    public sealed class OrganizationSignatoryException : Exception
    {
        public OrganizationSignatoryException(int statusCode, string message) : base(message) => StatusCode = statusCode;
        public int StatusCode { get; }
    }

    public sealed record OrganizationSignatoryDto(
        int OrganizationId,
        string OrganizationName,
        string? SignatoryName,
        string? SignatoryTitle,
        bool HasSignature);

    public interface IOrganizationSignatoryService
    {
        Task<OrganizationSignatoryDto> GetAsync(CancellationToken ct = default);
        Task<OrganizationSignatoryDto> UpdateAsync(string? name, string? title, CancellationToken ct = default);
        Task<OrganizationSignatoryDto> SaveSignatureAsync(IFormFile? file, CancellationToken ct = default);
        Task<OrganizationSignatoryDto> RemoveSignatureAsync(CancellationToken ct = default);
        /// <summary>The signature image of the caller's organization, or null when there is none.</summary>
        Task<(Stream Content, string ContentType)?> OpenSignatureAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// The authorized signatory printed on an organization's certificates (name, title and signature image).
    /// The organization always comes from the signed-in user's token, so one institute can never read or
    /// change another's signatory. The signature image is stored privately under App_Data.
    /// </summary>
    public class OrganizationSignatoryService : IOrganizationSignatoryService
    {
        public const long MaxBytes = 1024 * 1024;
        public const int MaxTextLength = 120;
        private const string Category = "certificatesignatures";   // folder name (letters and digits only)

        private readonly ApplicationDbContext _context;
        private readonly ITenantContext _tenant;
        private readonly IPrivateFileStorage _storage;

        public OrganizationSignatoryService(ApplicationDbContext context, ITenantContext tenant, IPrivateFileStorage storage)
        {
            _context = context;
            _tenant = tenant;
            _storage = storage;
        }

        public async Task<OrganizationSignatoryDto> GetAsync(CancellationToken ct = default)
        {
            var organizationId = _tenant.OrganizationId;
            var row = await _context.Organizations.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId)
                .Select(o => new { o.OrganizationId, o.OrganizationName, o.CertificateSignatoryName, o.CertificateSignatoryTitle, o.CertificateSignaturePath })
                .FirstOrDefaultAsync(ct)
                ?? throw new OrganizationSignatoryException(404, "Organization not found.");
            return new OrganizationSignatoryDto(row.OrganizationId, row.OrganizationName, row.CertificateSignatoryName,
                row.CertificateSignatoryTitle, !string.IsNullOrWhiteSpace(row.CertificateSignaturePath));
        }

        public async Task<OrganizationSignatoryDto> UpdateAsync(string? name, string? title, CancellationToken ct = default)
        {
            name = Clean(name, "Signatory name");
            title = Clean(title, "Signatory title");
            if (name == null)
                throw new OrganizationSignatoryException(400, "Signatory name is required.");

            var organization = await FindAsync(ct);
            organization.CertificateSignatoryName = name;
            organization.CertificateSignatoryTitle = title;
            await _context.SaveChangesAsync(ct);
            return await GetAsync(ct);
        }

        public async Task<OrganizationSignatoryDto> SaveSignatureAsync(IFormFile? file, CancellationToken ct = default)
        {
            var organization = await FindAsync(ct);
            if (file == null || file.Length == 0)
                throw new OrganizationSignatoryException(400, "Please choose a signature image.");
            if (file.Length > MaxBytes)
                throw new OrganizationSignatoryException(400, "The signature image must be 1 MB or smaller.");

            // PNG or JPG only: certificate PDFs embed the image directly and SVG can carry script.
            var head = new byte[16];
            await using (var input = file.OpenReadStream())
            {
                var read = await input.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
                Array.Resize(ref head, read);
            }
            var type = PrivateFileStorage.DetectImageType(head);
            if (type == null || type.Value.ContentType == "image/webp")
                throw new OrganizationSignatoryException(400, "Only PNG or JPG signature images are allowed.");

            var (image, error) = await _storage.SaveImageAsync(file, Category, organization.OrganizationId, MaxBytes, ct);
            if (image == null)
                throw new OrganizationSignatoryException(400, error ?? "The signature image could not be saved.");

            var oldPath = organization.CertificateSignaturePath;
            organization.CertificateSignaturePath = image.StoragePath;
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch
            {
                _storage.TryDelete(image.StoragePath);   // no orphan file when the record was not updated
                throw;
            }
            if (!string.IsNullOrWhiteSpace(oldPath) && oldPath != image.StoragePath)
                _storage.TryDelete(oldPath);
            return await GetAsync(ct);
        }

        public async Task<OrganizationSignatoryDto> RemoveSignatureAsync(CancellationToken ct = default)
        {
            var organization = await FindAsync(ct);
            var oldPath = organization.CertificateSignaturePath;
            if (!string.IsNullOrWhiteSpace(oldPath))
            {
                organization.CertificateSignaturePath = null;
                await _context.SaveChangesAsync(ct);
                _storage.TryDelete(oldPath);
            }
            return await GetAsync(ct);
        }

        public async Task<(Stream Content, string ContentType)?> OpenSignatureAsync(CancellationToken ct = default)
        {
            var organizationId = _tenant.OrganizationId;
            var path = await _context.Organizations.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId)
                .Select(o => o.CertificateSignaturePath)
                .FirstOrDefaultAsync(ct);
            // Stored keys are always App_Data/certificatesignatures/{organizationId}/...: anything else is refused.
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith($"{Category}/{organizationId}/", StringComparison.Ordinal))
                return null;
            var stream = _storage.OpenRead(path);
            if (stream == null)
                return null;
            var contentType = path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
            return (stream, contentType);
        }

        private async Task<Models.Organization> FindAsync(CancellationToken ct)
        {
            var organizationId = _tenant.OrganizationId;
            return await _context.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw new OrganizationSignatoryException(404, "Organization not found.");
        }

        private static string? Clean(string? value, string label)
        {
            var text = string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (text.Length == 0)
                return null;
            if (text.Length > MaxTextLength)
                throw new OrganizationSignatoryException(400, $"{label} must be {MaxTextLength} characters or fewer.");
            return text;
        }
    }
}
