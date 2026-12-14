using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.Team;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Teams belong to an organization through their department. Every action is
    /// limited to the caller's organization (from the token); another
    /// organization's team, department or manager is treated as not found.
    /// </summary>
    [ApiController]
    [Route("api/v1/organization/teams")]
    public class TeamController : ControllerBase
    {
        private readonly ITeamService _service;
        private readonly ITenantGuard _tenant;

        public TeamController(ITeamService service, ITenantGuard tenant)
        {
            _service = service;
            _tenant = tenant;
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateTeamDto dto)
        {
            if (!await _tenant.OwnsDepartmentAsync(dto.DepartmentId))
                return BadRequest(new { Message = "Department not found." });
            if (dto.ManagerId is int managerId && !await _tenant.OwnsEmployeeAsync(managerId))
                return BadRequest(new { Message = "Manager not found." });

            var result = await _service.AddTeamAsync(dto);
            return Ok(new { Message = result });
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var own = await _tenant.DepartmentIdsAsync();
            var result = (await _service.GetTeamsAsync()).Where(t => own.Contains(t.DepartmentId)).ToList();
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            if (!await _tenant.OwnsTeamAsync(id)) return NotFound();
            var result = await _service.GetTeamByIdAsync(id);
            if (result == null) return NotFound();
            return Ok(result);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, UpdateTeamDto dto)
        {
            if (!await _tenant.OwnsTeamAsync(id)) return NotFound();
            if (!await _tenant.OwnsDepartmentAsync(dto.DepartmentId))
                return BadRequest(new { Message = "Department not found." });
            if (dto.ManagerId is int managerId && !await _tenant.OwnsEmployeeAsync(managerId))
                return BadRequest(new { Message = "Manager not found." });

            var result = await _service.UpdateTeamAsync(id, dto);
            return Ok(new { Message = result });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await _tenant.OwnsTeamAsync(id)) return NotFound();
            var result = await _service.DeleteTeamAsync(id);
            return Ok(new { Message = result });
        }
    }
}
