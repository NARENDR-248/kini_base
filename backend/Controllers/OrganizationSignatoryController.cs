using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    public class OrganizationSignatoryInput
    {
        public string? SignatoryName { get; set; }
        public string? SignatoryTitle { get; set; }
    }

    /// <summary>
    /// Authorized signatory printed on the signed-in user's organization certificates (never an id from the
    /// request). The signature image is private: it is only returned by GET .../signature to that
    /// organization's signed-in users.
    /// </summary>
    [ApiController]
    [Route("api/v1/organization/certificate-signatory")]
    public class OrganizationSignatoryController : ControllerBase
    {
        private readonly IOrganizationSignatoryService _signatory;

        public OrganizationSignatoryController(IOrganizationSignatoryService signatory)
        {
            _signatory = signatory;
        }

        // GET /api/v1/organization/certificate-signatory
        [HttpGet]
        [Authorize]
        public Task<IActionResult> Get() =>
            Run(async () => Ok(new { success = true, data = await _signatory.GetAsync(HttpContext.RequestAborted) }));

        // PUT /api/v1/organization/certificate-signatory  { signatoryName, signatoryTitle }
        [HttpPut]
        [Authorize(Roles = "OrganizationAdmin,Organization")]
        public Task<IActionResult> Update([FromBody] OrganizationSignatoryInput input) =>
            Run(async () => Ok(new
            {
                success = true,
                message = "Certificate signatory saved.",
                data = await _signatory.UpdateAsync(input?.SignatoryName, input?.SignatoryTitle, HttpContext.RequestAborted)
            }));

        // GET /api/v1/organization/certificate-signatory/signature  — image bytes
        [HttpGet("signature")]
        [Authorize]
        public Task<IActionResult> Signature() =>
            Run(async () =>
            {
                var file = await _signatory.OpenSignatureAsync(HttpContext.RequestAborted);
                if (file == null)
                    return NotFound(new { success = false, code = "NO_SIGNATURE", message = "No signature image has been uploaded." });
                Response.Headers.CacheControl = "private, no-store";
                return File(file.Value.Content, file.Value.ContentType);
            });

        // POST /api/v1/organization/certificate-signatory/signature  multipart "file": PNG or JPG, max 1 MB
        [HttpPost("signature")]
        [Authorize(Roles = "OrganizationAdmin,Organization")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(OrganizationSignatoryService.MaxBytes + 64 * 1024)]
        public Task<IActionResult> UploadSignature(IFormFile? file) =>
            Run(async () => Ok(new
            {
                success = true,
                message = "Signature uploaded.",
                data = await _signatory.SaveSignatureAsync(file, HttpContext.RequestAborted)
            }));

        // DELETE /api/v1/organization/certificate-signatory/signature
        [HttpDelete("signature")]
        [Authorize(Roles = "OrganizationAdmin,Organization")]
        public Task<IActionResult> RemoveSignature() =>
            Run(async () => Ok(new
            {
                success = true,
                message = "Signature removed.",
                data = await _signatory.RemoveSignatureAsync(HttpContext.RequestAborted)
            }));

        private static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (OrganizationSignatoryException ex)
            {
                return new ObjectResult(new { success = false, message = ex.Message }) { StatusCode = ex.StatusCode };
            }
            catch (UnauthorizedAccessException ex)
            {
                return new UnauthorizedObjectResult(new { success = false, message = ex.Message });
            }
        }
    }
}
