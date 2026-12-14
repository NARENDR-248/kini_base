using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.Mentor;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers.v1
{
    [ApiController]
    [Route("api/v1/organization/mentors")]
    [Authorize]
    // HRMS Phase 0 (B2): mentors are employees, so this API uses the existing "Employees" permission module.
    // Organization admins pass every permission check (existing rule); HR users need the matching grant.
    // A mentor without that grant may read only their own record (the mentor portal looks itself up here).
    // Everyone else, students included, is refused.
    public class MentorController : ControllerBase
    {
        private const string ViewPolicy = "Permission:Employees:view";

        private readonly IMentorService _mentorService;
        private readonly IAuthorizationService _authorization;

        public MentorController(
            IMentorService mentorService,
            IAuthorizationService authorization)
        {
            _mentorService = mentorService;
            _authorization = authorization;
        }

        private async Task<bool> CanViewAllAsync() =>
            (await _authorization.AuthorizeAsync(User, ViewPolicy)).Succeeded;

        /// <summary>The caller's own MentorId when the caller is a mentor, otherwise null.</summary>
        private async Task<int?> OwnMentorIdAsync()
        {
            if (!User.IsInRole("Mentor")) return null;
            return int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)
                ? await _mentorService.GetMentorIdForUserAsync(userId)
                : null;
        }

        // =====================================================
        // GET ALL MENTORS
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] MentorQueryParameters query)
        {
            if (!await CanViewAllAsync())
            {
                var own = await OwnMentorIdAsync();
                if (own == null) return Forbid();

                // Only the caller's own row, whatever filters were sent.
                var mine = await _mentorService.GetOwnListItemAsync(own.Value, query);
                return Ok(new { TotalCount = mine.Count, Data = mine });
            }

            var result =
                await _mentorService
                    .GetAllAsync(query);

            return Ok(new
            {
                TotalCount =
                    result.TotalCount,

                Data =
                    result.Mentors
            });
        }

        // =====================================================
        // GET MENTOR BY ID
        // =====================================================

        [HttpGet("{mentorId:int}")]
        public async Task<IActionResult> GetById(
            int mentorId)
        {
            if (!await CanViewAllAsync() && await OwnMentorIdAsync() != mentorId)
                return Forbid();

            var mentor =
                await _mentorService
                    .GetByIdAsync(mentorId);

            if (mentor == null)
            {
                return NotFound(new
                {
                    Message =
                        "Mentor not found."
                });
            }

            return Ok(mentor);
        }

        // =====================================================
        // CREATE MENTOR
        // =====================================================

        [HttpPost]
        [HasPermission("Employees", "add")]
        public async Task<IActionResult> Create(
            [FromBody] CreateMentorDto dto)
        {
            try
            {
                var result =
                    await _mentorService
                        .CreateAsync(dto);

                if (!result)
                {
                    return BadRequest(new
                    {
                        Message =
                            "Unable to create mentor."
                    });
                }

                return Ok(new
                {
                    Message =
                        "Mentor created successfully."
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        // =====================================================
        // UPDATE MENTOR
        // =====================================================

        [HttpPut("{mentorId:int}")]
        [HasPermission("Employees", "edit")]
        public async Task<IActionResult> Update(
            int mentorId,
            [FromBody] UpdateMentorDto dto)
        {
            try
            {
                var result =
                    await _mentorService
                        .UpdateAsync(
                            mentorId,
                            dto);

                if (!result)
                {
                    return NotFound(new
                    {
                        Message =
                            "Mentor not found."
                    });
                }

                return Ok(new
                {
                    Message =
                        "Mentor updated successfully."
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    Message = ex.Message
                });
            }
        }

        // =====================================================
        // DELETE MENTOR
        // =====================================================

        [HttpDelete("{mentorId:int}")]
        [HasPermission("Employees", "delete")]
        public async Task<IActionResult> Delete(
            int mentorId)
        {
            var result =
                await _mentorService
                    .DeleteAsync(mentorId);

            if (!result)
            {
                return NotFound(new
                {
                    Message =
                        "Mentor not found."
                });
            }

            return Ok(new
            {
                Message =
                    "Mentor deleted successfully."
            });
        }
    }
}