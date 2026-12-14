using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Controllers
{
    public class WebsiteAddressInput { public string? Slug { get; set; } }

    /// <summary>
    /// Phase 6C: the Institute Admin's website settings. The institute always comes from the signed-in token,
    /// never from the request. Edits change the draft only; Publish makes them visible.
    /// </summary>
    [ApiController]
    [Authorize(Roles = "OrganizationAdmin,Organization")]
    [Route("api/v1/organization/website")]
    public class OrganizationWebsiteController : ControllerBase
    {
        private readonly OrganizationWebsiteService _website;
        private readonly InstituteSiteService _sites;
        private readonly ITenantContext _tenant;
        private readonly WebsitePeopleService _people;
        private readonly WebsiteEnquiryWorkService _enquiries;
        private readonly EnquiryActorFactory _actors;

        public OrganizationWebsiteController(OrganizationWebsiteService website, InstituteSiteService sites, ITenantContext tenant, WebsitePeopleService people,
            WebsiteEnquiryWorkService enquiries, EnquiryActorFactory actors)
        {
            _enquiries = enquiries;
            _actors = actors;
            _website = website;
            _sites = sites;
            _tenant = tenant;
            _people = people;
        }

        private int UserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

        [HttpGet]
        public Task<IActionResult> Get(CancellationToken ct) => BillingResults.Run(async () => Ok(await _website.GetAsync(ct)));

        [HttpPut]
        public Task<IActionResult> SaveDraft([FromBody] WebsiteContentInput input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _website.SaveDraftAsync(input, ct)));

        [HttpPut("address")]
        public Task<IActionResult> SetAddress([FromBody] WebsiteAddressInput input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _website.SetAddressAsync(input.Slug, UserId, ct)));

        [HttpPost("banner")]
        [RequestSizeLimit(4 * 1024 * 1024)]
        public Task<IActionResult> UploadBanner(IFormFile? file, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _website.SaveBannerAsync(file, ct)));

        [HttpDelete("banner")]
        public Task<IActionResult> RemoveBanner(CancellationToken ct) => BillingResults.Run(async () => Ok(await _website.RemoveBannerAsync(ct)));

        /// <summary>The draft, rendered with the same data as the live site (only this institute's).</summary>
        [HttpGet("preview")]
        public Task<IActionResult> Preview(CancellationToken ct) =>
            BillingResults.Run(async () => Ok(new { status = "preview", site = await _sites.GetDraftPreviewAsync(_tenant.OrganizationId, ct) }));

        [HttpPost("publish")]
        public Task<IActionResult> Publish(CancellationToken ct) => BillingResults.Run(async () => Ok(await _website.PublishAsync(UserId, ct)));

        [HttpPost("unpublish")]
        public Task<IActionResult> Unpublish(CancellationToken ct) => BillingResults.Run(async () => Ok(await _website.UnpublishAsync(UserId, ct)));

        // ---- Phase 6C.2: testimonials (shown only when published) and mentors on the website (opt-in) ----

        // ---------------- Website enquiries (Phase 7C status, Phase 7D assignment / follow-ups / history) ----------------

        private Task<IActionResult> Enquiry(Func<EnquiryActor, CancellationToken, Task<object>> action, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await action(await _actors.StaffAsync(User, ct), ct)));

        /// <summary>This institute's enquiries. assignedTo = unassigned | employee id; followUp = upcoming | overdue | none.</summary>
        [HttpGet("enquiries")]
        public Task<IActionResult> Enquiries([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? search = null,
            [FromQuery] string? status = null, [FromQuery] string? assignedTo = null, [FromQuery] string? followUp = null,
            [FromQuery] string? conversion = null, CancellationToken ct = default) =>
            Enquiry(async (a, c) => await _enquiries.ListAsync(a, page, pageSize, search, status, assignedTo, followUp, c, conversion), ct);

        /// <summary>Phase 7H: enquiry analytics. range = all | 30d | 90d | 12m.</summary>
        [HttpGet("enquiries/analytics")]
        public Task<IActionResult> EnquiryAnalytics([FromQuery] string? range, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.AnalyticsAsync(a, range, c), ct);

        // Phase 7G: enquiry -> admission (through the existing guest enrollment; nothing here creates students).
        [HttpGet("enquiries/admission-courses")]
        public Task<IActionResult> AdmissionCourses(CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.AdmissionCoursesAsync(a.OrganizationId, c), ct);

        [HttpPost("enquiries/{id:int}/admission")]
        public Task<IActionResult> StartAdmission(int id, [FromBody] EnquiryAdmissionInput input, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.StartAdmissionAsync(a, id, input?.CourseId, c), ct);

        [HttpGet("enquiries/{id:int}/admission/applications")]
        public Task<IActionResult> LinkableApplications(int id, [FromQuery] string? search, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.LinkableApplicationsAsync(a, id, search, c), ct);

        [HttpPut("enquiries/{id:int}/admission/application")]
        public Task<IActionResult> LinkApplication(int id, [FromBody] EnquiryLinkInput input, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.LinkApplicationAsync(a, id, input?.CourseEnrollmentId, c), ct);

        [HttpGet("enquiries/assignees")]
        public Task<IActionResult> EnquiryAssignees(CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.AssigneesAsync(a.OrganizationId, c), ct);

        [HttpGet("enquiries/{id:int}")]
        public Task<IActionResult> EnquiryDetail(int id, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.DetailAsync(a, id, c), ct);

        [HttpPut("enquiries/{id:int}/status")]
        public Task<IActionResult> SetEnquiryStatus(int id, [FromBody] EnquiryStatusInput input, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.SetStatusAsync(a, id, input?.Status, EnquiryActorFactory.UserIdOf(a), c), ct);

        [HttpPut("enquiries/{id:int}/assignee")]
        public Task<IActionResult> AssignEnquiry(int id, [FromBody] EnquiryAssignInput input, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.AssignAsync(a, id, input?.EmployeeId, c), ct);

        [HttpPost("enquiries/{id:int}/follow-ups")]
        public Task<IActionResult> AddEnquiryFollowUp(int id, [FromBody] EnquiryFollowUpInput input, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.AddFollowUpAsync(a, id, input, c), ct);

        [HttpPut("enquiries/{id:int}/follow-ups/{followUpId:int}")]
        public Task<IActionResult> CloseEnquiryFollowUp(int id, int followUpId, [FromBody] EnquiryFollowUpCloseInput input, CancellationToken ct) =>
            Enquiry(async (a, c) => await _enquiries.CloseFollowUpAsync(a, id, followUpId, input, c), ct);

        [HttpGet("testimonials")]
        public Task<IActionResult> Testimonials(CancellationToken ct) => BillingResults.Run(async () => Ok(await _people.ListTestimonialsAsync(ct)));

        [HttpPost("testimonials")]
        public Task<IActionResult> AddTestimonial([FromBody] TestimonialInput input, CancellationToken ct) =>
            BillingResults.Run(async () => StatusCode(StatusCodes.Status201Created, await _people.CreateTestimonialAsync(input, UserId, ct)));

        [HttpPut("testimonials/{id:int}")]
        public Task<IActionResult> UpdateTestimonial(int id, [FromBody] TestimonialInput input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _people.UpdateTestimonialAsync(id, input, ct)));

        [HttpDelete("testimonials/{id:int}")]
        public Task<IActionResult> DeleteTestimonial(int id, CancellationToken ct) =>
            BillingResults.Run(async () => { await _people.DeleteTestimonialAsync(id, ct); return NoContent(); });

        [HttpGet("mentors")]
        public Task<IActionResult> Mentors(CancellationToken ct) => BillingResults.Run(async () => Ok(await _people.ListMentorsAsync(ct)));

        [HttpPut("mentors/{mentorId:int}")]
        public Task<IActionResult> UpdateMentor(int mentorId, [FromBody] MentorWebsiteProfileInput input, CancellationToken ct) =>
            BillingResults.Run(async () => Ok(await _people.UpdateMentorAsync(mentorId, input, ct)));
    }
}
