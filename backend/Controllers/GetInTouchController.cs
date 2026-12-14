using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories.Interfaces;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class GetInTouchController : ControllerBase
    {
        private readonly IGetInTouchRepository _repository;
        private readonly int _siteOrganizationId;

        public GetInTouchController(IGetInTouchRepository repository, IOptions<PublicSiteOptions>? publicSite = null)
        {
            _repository = repository;
            _siteOrganizationId = publicSite?.Value.OrganizationId ?? new PublicSiteOptions().OrganizationId;
        }

        // Public endpoint used by the website contact form.
        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] GetInTouchDto dto)
        {
            // This form is on the main public site, which belongs to PublicSite:OrganizationId (KINI).
            var result = await _repository.CreateAsync(dto, _siteOrganizationId, EnquirySources.InstituteSite);

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Id },
                new
                {
                    Success = true,
                    Message = "Thank you for contacting Kini EdX Hub.",
                    Data = new
                    {
                        result.Id,
                        result.Name,
                        result.Email,
                        result.Subject,
                        result.CreatedDate
                    }
                });
        }

        // Contact submissions hold personal details: only Super Admin staff with organizations.view.
        // (Previously any signed-in user, including students and other institutes, could read them all.)
        [Authorize(Roles = JwtService.SuperAdminRole)]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var result = await _repository.GetAllAsync();
            return Ok(new
            {
                Success = true,
                Message = "Contact submissions retrieved successfully.",
                Data = result
            });
        }

        [Authorize(Roles = JwtService.SuperAdminRole)]
        [PlatformPermission(PlatformPermissionCodes.OrganizationsView)]
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var result = await _repository.GetByIdAsync(id);

            if (result == null)
            {
                return NotFound(new
                {
                    Success = false,
                    Message = "Contact submission not found."
                });
            }

            return Ok(new
            {
                Success = true,
                Message = "Contact submission retrieved successfully.",
                Data = result
            });
        }
    }
}
