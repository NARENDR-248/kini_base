using System.Security.Claims;
using TalentSphereAPI.Services.Interview;

namespace TalentSphereAPI.Services.ModuleProgress
{
    /// <summary>
    /// Module-progress timestamps are stored in UTC, but MySQL returns them with an unspecified
    /// kind, which serializes without a "Z" and is then read as local time by browsers.
    /// </summary>
    public static class ProgressTime
    {
        public static DateTime AsUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);

        public static DateTime? AsUtc(DateTime? value) => value is DateTime v ? AsUtc(v) : null;
    }

    public class ModuleProgressException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public object? Details { get; }

        public ModuleProgressException(int statusCode, string code, string message, object? details = null) : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Details = details;
        }

        public static ModuleProgressException NotFound(string what) => new(404, "NOT_FOUND", $"{what} was not found.");
        public static ModuleProgressException Forbidden(string message) => new(403, "FORBIDDEN", message);
        public static ModuleProgressException Invalid(string code, string message, object? details = null) => new(400, code, message, details);
        public static ModuleProgressException Conflict(string code, string message) => new(409, code, message);
    }

    public enum ProgressActorKind
    {
        Student,
        Mentor,
        /// <summary>Organization owner login, or a Users row with the Organization role.</summary>
        OrganizationAdmin,
        /// <summary>Other organization users (HR, operations, employees …); limited by their HasPermission grants.</summary>
        Staff,
    }

    /// <summary>Who is calling. Everything comes from the token and the database, never from the request.</summary>
    public sealed record ProgressActor(ProgressActorKind Kind, int OrganizationId, string Key, int? StudentId = null, int? MentorId = null)
    {
        public bool IsOrganizationAdmin => Kind == ProgressActorKind.OrganizationAdmin;
        public bool IsOrganizationSide => Kind is ProgressActorKind.OrganizationAdmin or ProgressActorKind.Staff;
    }

    public interface IProgressActorResolver
    {
        Task<ProgressActor> ResolveAsync(ClaimsPrincipal user, CancellationToken ct = default);
    }

    /// <summary>Reuses the existing identity checks: the Interview Coach guard (students, mentors) and the organization actor resolver.</summary>
    public class ProgressActorResolver : IProgressActorResolver
    {
        private readonly IInterviewAccessGuard _guard;
        private readonly IOrganizationActorResolver _organizations;

        public ProgressActorResolver(IInterviewAccessGuard guard, IOrganizationActorResolver organizations)
        {
            _guard = guard;
            _organizations = organizations;
        }

        public async Task<ProgressActor> ResolveAsync(ClaimsPrincipal user, CancellationToken ct = default)
        {
            if (user.IsInRole("SuperAdmin"))
                throw ModuleProgressException.Forbidden("Course progress is managed inside an organization.");
            try
            {
                if (user.IsInRole("Student"))
                {
                    var s = await _guard.StudentAsync(user, ct);
                    return new ProgressActor(ProgressActorKind.Student, s.OrganizationId, $"Student:{s.StudentId}", StudentId: s.StudentId);
                }
                if (user.IsInRole("Mentor"))
                {
                    var m = await _guard.MentorAsync(user, ct);
                    return new ProgressActor(ProgressActorKind.Mentor, m.OrganizationId, $"Mentor:{m.MentorId}", MentorId: m.MentorId);
                }
                var actor = await _organizations.ResolveAsync(user, ct);
                return new ProgressActor(
                    actor.IsOrganizationAdmin ? ProgressActorKind.OrganizationAdmin : ProgressActorKind.Staff,
                    actor.OrganizationId,
                    actor.Actor);
            }
            catch (InterviewException ex)
            {
                throw new ModuleProgressException(ex.StatusCode, ex.Code, ex.Message);
            }
            catch (EnrollmentWorkflowException ex)
            {
                throw new ModuleProgressException(ex.StatusCode, ex.Code, "You do not have access to this organization's courses.");
            }
        }
    }
}
