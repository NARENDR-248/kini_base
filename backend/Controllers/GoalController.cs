using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.Goals;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Goals belong to an organization through their owner employee. Every
    /// action is limited to the caller's organization (from the token).
    /// </summary>
    [ApiController]
    [Route("api/v1/goals")]
    public class GoalController : ControllerBase
    {
        private readonly IGoalService _service;
        private readonly ITenantGuard _tenant;

        public GoalController(IGoalService service, ITenantGuard tenant)
        {
            _service = service;
            _tenant = tenant;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllGoals()
        {
            var own = await _tenant.EmployeeIdsAsync();
            var goals = (await _service.GetAllGoalsAsync()).Where(g => own.Contains(g.OwnerId)).ToList();
            return Ok(goals);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetGoalById(int id)
        {
            if (!await _tenant.OwnsGoalAsync(id)) return NotFound("Goal not found.");
            var goal = await _service.GetGoalByIdAsync(id);
            if (goal == null) return NotFound("Goal not found.");
            return Ok(goal);
        }

        [HttpPost]
        public async Task<IActionResult> CreateGoal(CreateGoalDto dto)
        {
            if (!await _tenant.OwnsEmployeeAsync(dto.OwnerId))
                return BadRequest("Goal owner not found.");
            var result = await _service.CreateGoalAsync(dto);
            return Ok(result);
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateGoal(int id, UpdateGoalDto dto)
        {
            if (!await _tenant.OwnsGoalAsync(id)) return NotFound("Goal not found.");
            if (!await _tenant.OwnsEmployeeAsync(dto.OwnerId))
                return BadRequest("Goal owner not found.");
            var result = await _service.UpdateGoalAsync(id, dto);
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteGoal(int id)
        {
            if (!await _tenant.OwnsGoalAsync(id)) return NotFound("Goal not found.");
            var result = await _service.DeleteGoalAsync(id);
            return Ok(result);
        }
    }
}
