using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>
    /// Phase 7D: turns the signed-in caller into an <see cref="EnquiryActor"/>. The institute comes from the database
    /// (OrganizationActorResolver), never from the request. Staff (owner login, Organization-role accounts) see every
    /// enquiry; an employee sees only those assigned to them and must be an active employee of that institute.
    /// </summary>
    public class EnquiryActorFactory
    {
        private readonly IOrganizationActorResolver _resolver;
        private readonly ApplicationDbContext _db;

        public EnquiryActorFactory(IOrganizationActorResolver resolver, ApplicationDbContext db)
        {
            _resolver = resolver;
            _db = db;
        }

        private async Task<OrganizationActor> ResolveAsync(ClaimsPrincipal user, CancellationToken ct)
        {
            try { return await _resolver.ResolveAsync(user, ct); }
            catch (EnrollmentWorkflowException) { throw new BillingException(403, "FORBIDDEN", "You don't have access to this institute's enquiries."); }
        }

        public async Task<EnquiryActor> StaffAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            var a = await ResolveAsync(user, ct);
            string name;
            if (a.UserId is int uid)
                name = await _db.Users.AsNoTracking().Where(u => u.UserId == uid).Select(u => (u.FirstName + " " + u.LastName).Trim()).FirstOrDefaultAsync(ct) ?? "Staff";
            else
                name = (await _db.Organizations.AsNoTracking().Where(o => o.OrganizationId == a.OrganizationId).Select(o => o.OrganizationName).FirstOrDefaultAsync(ct) ?? "Institute") + " (admin)";
            return new EnquiryActor(a.OrganizationId, a.Actor, name, SeesAll: true, EmployeeId: null);
        }

        public async Task<EnquiryActor> EmployeeAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            var a = await ResolveAsync(user, ct);
            if (a.UserId is not int uid) throw new BillingException(403, "FORBIDDEN", "This page is for staff members.");
            var emp = await _db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == uid && e.OrganizationId == a.OrganizationId && !e.IsDeleted, ct);
            if (emp == null || emp.Status != "Active") throw new BillingException(403, "FORBIDDEN", "Only active staff members can work on enquiries.");
            return new EnquiryActor(a.OrganizationId, a.Actor, (emp.FirstName + " " + emp.LastName).Trim(), SeesAll: false, EmployeeId: emp.EmployeeId);
        }

        /// <summary>A real user id for StatusUpdatedBy (NULL for the owner login, whose token carries the institute id).</summary>
        public static int? UserIdOf(EnquiryActor actor) =>
            actor.Actor.StartsWith("User:", StringComparison.Ordinal) && int.TryParse(actor.Actor[5..], out var id) ? id : null;
    }
}
