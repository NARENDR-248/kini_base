using Microsoft.AspNetCore.Mvc;

using TalentSphereAPI.Authorization;

using TalentSphereAPI.DTOs;

using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers

{

    [ApiController]

    [Route("api/[controller]")]

    public class RoleCompetencyController : ControllerBase

    {

        private readonly IRoleCompetencyService _service;

        private readonly ITenantGuard _tenant;

        public RoleCompetencyController(

            IRoleCompetencyService service, ITenantGuard tenant)

        {

            _service = service;

            _tenant = tenant;

        }

        // Both ends of the link must belong to the caller's organization.
        private async Task<bool> OwnsBothAsync(int roleId, int competencyId) =>
            await _tenant.OwnsRoleAsync(roleId) && await _tenant.OwnsCompetencyAsync(competencyId);

        [HttpGet]

        public async Task<IActionResult> GetAll()

        {

            return Ok(await _service.GetAllAsync());

        }

        [HttpGet("{id}")]

        public async Task<IActionResult> GetById(int id)

        {

            var result = await _service.GetByIdAsync(id);

            if (result == null)

                return NotFound();

            return Ok(result);

        }

        [HttpPost]

        public async Task<IActionResult> Create(

            CreateRoleCompetencyDto dto)

        {
            if (!await OwnsBothAsync(dto.RoleId, dto.CompetencyId))
                return BadRequest(new { message = "Role or competency not found." });

            await _service.CreateAsync(dto);

            return Ok(new

            {

                Message = "Role Competency Created Successfully"

            });

        }

        [HttpPut("{id}")]

        public async Task<IActionResult> Update(

            int id,

            UpdateRoleCompetencyDto dto)

        {
            if (!await OwnsBothAsync(dto.RoleId, dto.CompetencyId))
                return BadRequest(new { message = "Role or competency not found." });

            var result =

                await _service.UpdateAsync(id, dto);

            if (!result)

                return NotFound();

            return Ok(new

            {

                Message = "Role Competency Updated Successfully"

            });

        }

        [HttpDelete("{id}")]

        public async Task<IActionResult> Delete(int id)

        {

            var result =

                await _service.DeleteAsync(id);

            if (!result)

                return NotFound();

            return Ok(new

            {

                Message = "Role Competency Deleted Successfully"

            });

        }

    }

}
