using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.DTOs.Career;
using TalentSphereAPI.Services.Career;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// AI Career Intelligence, Phase 1: the signed-in student's career profile.
    /// Students only. The student and the institute come from the token's StudentId and OrganizationId
    /// claims (the student's session is checked when the token is validated); no id is read from the request.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "Student")]
    [Route("api/career/profile")]
    public class CareerProfileController : ControllerBase
    {
        private readonly ICareerProfileService _profiles;

        public CareerProfileController(ICareerProfileService profiles) => _profiles = profiles;

        private int StudentId => int.TryParse(User.FindFirst("StudentId")?.Value, out var id) ? id : 0;
        private int OrganizationId => int.TryParse(User.FindFirst("OrganizationId")?.Value, out var id) ? id : 0;

        [HttpPost]
        public Task<IActionResult> Create([FromBody] CareerProfileInput input, CancellationToken ct) =>
            Run(async () =>
            {
                var profile = await _profiles.CreateAsync(StudentId, OrganizationId, input, ct);
                return StatusCode(StatusCodes.Status201Created, new { success = true, message = "Career profile created.", data = profile });
            });

        [HttpGet]
        public Task<IActionResult> Get(CancellationToken ct) =>
            Run(async () => Ok(new { success = true, message = "Career profile retrieved.", data = await _profiles.GetAsync(StudentId, OrganizationId, ct) }));

        [HttpPut]
        public Task<IActionResult> Update([FromBody] CareerProfileInput input, CancellationToken ct) =>
            Run(async () => Ok(new { success = true, message = "Career profile saved.", data = await _profiles.UpdateAsync(StudentId, OrganizationId, input, ct) }));

        [HttpGet("completion")]
        public Task<IActionResult> Completion(CancellationToken ct) =>
            Run(async () => Ok(new { success = true, message = "Profile completion calculated.", data = await _profiles.GetCompletionAsync(StudentId, OrganizationId, ct) }));

        private static async Task<IActionResult> Run(Func<Task<IActionResult>> action)
        {
            try
            {
                return await action();
            }
            catch (CareerProfileException ex)
            {
                return new ObjectResult(new { success = false, code = ex.Code, message = ex.Message, errors = ex.Errors }) { StatusCode = ex.StatusCode };
            }
        }
    }
}
