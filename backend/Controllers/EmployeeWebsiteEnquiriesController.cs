using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Phase 7D: "My Enquiries" for staff. Needs the "Website Enquiries" permission (view to see, edit to change status and
    /// follow-ups). Only enquiries assigned to the signed-in employee are visible; assignment stays with the institute admin.
    /// </summary>
    [ApiController]
    [Authorize]
    [Route("api/v1/employee/website-enquiries")]
    public class EmployeeWebsiteEnquiriesController : ControllerBase
    {
        private readonly WebsiteEnquiryWorkService _enquiries;
        private readonly EnquiryActorFactory _actors;

        public EmployeeWebsiteEnquiriesController(WebsiteEnquiryWorkService enquiries, EnquiryActorFactory actors)
        {
            _enquiries = enquiries;
            _actors = actors;
        }

        private Task<IActionResult> Run(Func<EnquiryActor, CancellationToken, Task<object>> action, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await action(await _actors.EmployeeAsync(User, ct), ct)));

        [HttpGet]
        [HasPermission("Website Enquiries", "view")]
        public Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null,
            [FromQuery] string? status = null, [FromQuery] string? followUp = null, [FromQuery] string? conversion = null, CancellationToken ct = default) =>
            Run(async (a, c) => await _enquiries.ListAsync(a, page, pageSize, search, status, null, followUp, c, conversion), ct);

        /// <summary>Phase 7H: analytics for the enquiries assigned to the signed-in employee.</summary>
        [HttpGet("analytics")]
        [HasPermission("Website Enquiries", "view")]
        public Task<IActionResult> Analytics([FromQuery] string? range, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.AnalyticsAsync(a, range, c), ct);

        // Phase 7G: start an admission for an assigned enquiry and link the enquirer's application.
        [HttpGet("admission-courses")]
        [HasPermission("Website Enquiries", "view")]
        public Task<IActionResult> AdmissionCourses(CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.AdmissionCoursesAsync(a.OrganizationId, c), ct);

        [HttpPost("{id:int}/admission")]
        [HasPermission("Website Enquiries", "edit")]
        public Task<IActionResult> StartAdmission(int id, [FromBody] EnquiryAdmissionInput input, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.StartAdmissionAsync(a, id, input?.CourseId, c), ct);

        [HttpGet("{id:int}/admission/applications")]
        [HasPermission("Website Enquiries", "edit")]
        public Task<IActionResult> LinkableApplications(int id, [FromQuery] string? search, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.LinkableApplicationsAsync(a, id, search, c), ct);

        [HttpPut("{id:int}/admission/application")]
        [HasPermission("Website Enquiries", "edit")]
        public Task<IActionResult> LinkApplication(int id, [FromBody] EnquiryLinkInput input, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.LinkApplicationAsync(a, id, input?.CourseEnrollmentId, c), ct);

        [HttpGet("{id:int}")]
        [HasPermission("Website Enquiries", "view")]
        public Task<IActionResult> Detail(int id, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.DetailAsync(a, id, c), ct);

        [HttpPut("{id:int}/status")]
        [HasPermission("Website Enquiries", "edit")]
        public Task<IActionResult> SetStatus(int id, [FromBody] EnquiryStatusInput input, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.SetStatusAsync(a, id, input?.Status, EnquiryActorFactory.UserIdOf(a), c), ct);

        [HttpPost("{id:int}/follow-ups")]
        [HasPermission("Website Enquiries", "edit")]
        public Task<IActionResult> AddFollowUp(int id, [FromBody] EnquiryFollowUpInput input, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.AddFollowUpAsync(a, id, input, c), ct);

        [HttpPut("{id:int}/follow-ups/{followUpId:int}")]
        [HasPermission("Website Enquiries", "edit")]
        public Task<IActionResult> CloseFollowUp(int id, int followUpId, [FromBody] EnquiryFollowUpCloseInput input, CancellationToken ct) =>
            Run(async (a, c) => await _enquiries.CloseFollowUpAsync(a, id, followUpId, input, c), ct);
    }
}
