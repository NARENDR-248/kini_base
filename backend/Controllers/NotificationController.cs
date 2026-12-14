using Microsoft.AspNetCore.Authorization;

using Microsoft.AspNetCore.Mvc;

using TalentSphereAPI.DTOs.Notification;
using TalentSphereAPI.Services.Interfaces;

using TalentSphereAPI.Services;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;

namespace TalentSphereAPI.Controllers

{

    [ApiController]

    [Route("api/v1/notifications")]

    [Authorize]

    public class NotificationController : ControllerBase

    {

        private readonly INotificationService _notificationService;
        private readonly ApplicationDbContext _db;

        public NotificationController(

            INotificationService notificationService,
            ApplicationDbContext db)

        {

            _notificationService = notificationService;
            _db = db;

        }

        /// <summary>The signed-in staff member's own staff record in their institute (HRMS Phase 2), or null.</summary>
        private async Task<int?> CallerEmployeeIdAsync()
        {
            var userId = Caller.UserId(User);
            var org = Caller.OrganizationId(User);
            if (userId == null || org == null) return null;
            return await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == userId && e.OrganizationId == org && !e.IsDeleted)
                .Select(e => (int?)e.EmployeeId).FirstOrDefaultAsync();
        }

        // ---------------------------------------------------------
        // Ownership: the ids in these routes come from the browser, so
        // each one is checked against the signed-in user's token.
        // ---------------------------------------------------------

        private int? CallerStudentId =>
            int.TryParse(User.FindFirst("StudentId")?.Value, out var id) && id > 0 ? id : null;

        private bool IsOrgAdminOf(int organizationId) =>
            (User.IsInRole(Caller.OrganizationAdminRole) || User.IsInRole("Organization"))
            && Caller.OrganizationId(User) == organizationId;

        private async Task<bool> OwnsMentorAsync(int mentorId)
        {
            var userId = Caller.UserId(User);
            if (userId == null || !User.IsInRole("Mentor")) return false;
            return await _db.Mentors.AsNoTracking().AnyAsync(m => m.MentorId == mentorId
                && _db.Employees.Any(e => e.EmployeeId == m.EmployeeId && e.UserId == userId));
        }

        private async Task<bool> OwnsNotificationAsync(int notificationId)
        {
            var n = await _db.Notifications.AsNoTracking()
                .Where(x => x.NotificationId == notificationId)
                .Select(x => new { x.StudentId, x.MentorId, x.OrganizationId, x.EmployeeId })
                .FirstOrDefaultAsync();
            if (n == null) return true; // let the service answer 404
            if (n.StudentId != null && n.StudentId == CallerStudentId) return true;
            if (n.MentorId != null && await OwnsMentorAsync(n.MentorId.Value)) return true;
            if (n.EmployeeId != null && n.EmployeeId == await CallerEmployeeIdAsync()) return true;
            return n.OrganizationId != null && IsOrgAdminOf(n.OrganizationId.Value);
        }


        // Student Notifications

        [HttpGet("student/{studentId}")]

        public async Task<IActionResult> GetStudentNotifications(

            int studentId,

            [FromQuery] NotificationQueryParameters query)

        {
            if (!(CallerStudentId == studentId)) return Forbid();


            var result =

                await _notificationService

                .GetStudentNotificationsAsync(

                    studentId,

                    query);

            return Ok(result);

        }


        // Mentor Notifications

        [HttpGet("mentor/{mentorId}")]

        public async Task<IActionResult> GetMentorNotifications(

            int mentorId,

            [FromQuery] NotificationQueryParameters query)

        {
            if (!(await OwnsMentorAsync(mentorId))) return Forbid();


            var result =

                await _notificationService

                .GetMentorNotificationsAsync(

                    mentorId,

                    query);

            return Ok(result);

        }


        // Student unread count

        [HttpGet("student/{studentId}/unread-count")]

        public async Task<IActionResult> GetStudentUnreadCount(

            int studentId)

        {
            if (!(CallerStudentId == studentId)) return Forbid();


            var count =

                await _notificationService

                .GetStudentUnreadCountAsync(studentId);

            return Ok(new

            {

                count

            });

        }


        // Mentor unread count

        [HttpGet("mentor/{mentorId}/unread-count")]

        public async Task<IActionResult> GetMentorUnreadCount(

            int mentorId)

        {
            if (!(await OwnsMentorAsync(mentorId))) return Forbid();


            var count =

                await _notificationService

                .GetMentorUnreadCountAsync(mentorId);

            return Ok(new

            {

                count

            });

        }


        // Mark single notification read

        [HttpPut("{notificationId}/read")]

        public async Task<IActionResult> MarkAsRead(

            int notificationId)

        {
            if (!(await OwnsNotificationAsync(notificationId))) return Forbid();


            var result =

                await _notificationService

                .MarkAsReadAsync(notificationId);

            if (!result)

                return NotFound();

            return Ok(new

            {

                message = "Notification marked as read"

            });

        }


        // Mark all student notifications read

        [HttpPut("student/{studentId}/read-all")]

        public async Task<IActionResult> MarkAllStudentRead(

            int studentId)

        {
            if (!(CallerStudentId == studentId)) return Forbid();


            var result =

                await _notificationService

                .MarkAllStudentNotificationsReadAsync(studentId);

            return Ok(new

            {

                success = result

            });

        }


        // Mark all mentor notifications read

        [HttpPut("mentor/{mentorId}/read-all")]

        public async Task<IActionResult> MarkAllMentorRead(

            int mentorId)

        {
            if (!(await OwnsMentorAsync(mentorId))) return Forbid();


            var result =

                await _notificationService

                .MarkAllMentorNotificationsReadAsync(mentorId);

            return Ok(new

            {

                success = result

            });

        }


        // Delete notification

        [HttpDelete("{notificationId}")]

        public async Task<IActionResult> DeleteNotification(

            int notificationId)

        {
            if (!(await OwnsNotificationAsync(notificationId))) return Forbid();


            var result =

                await _notificationService

                .DeleteNotificationAsync(notificationId);

            if (!result)

                return NotFound();

            return Ok(new

            {

                message = "Notification deleted"

            });

        }
        // =========================================================
        // ORGANIZATION NOTIFICATIONS
        // =========================================================

        [HttpGet("organization/{organizationId}")]
        public async Task<IActionResult>
            GetOrganizationNotifications(
                int organizationId,
                [FromQuery]
        NotificationQueryParameters query)
        {
            if (!(IsOrgAdminOf(organizationId))) return Forbid();

            var result =
                await _notificationService
                    .GetOrganizationNotificationsAsync(
                        organizationId,
                        query);

            return Ok(result);
        }


        // =========================================================
        // ORGANIZATION UNREAD COUNT
        // =========================================================

        [HttpGet("organization/{organizationId}/unread-count")]
        public async Task<IActionResult>
            GetOrganizationUnreadCount(
                int organizationId)
        {
            if (!(IsOrgAdminOf(organizationId))) return Forbid();

            var count =
                await _notificationService
                    .GetOrganizationUnreadCountAsync(
                        organizationId);

            return Ok(new
            {
                count
            });
        }


        // =========================================================
        // MARK ALL ORGANIZATION NOTIFICATIONS READ
        // =========================================================

        [HttpPut("organization/{organizationId}/read-all")]
        public async Task<IActionResult>
            MarkAllOrganizationRead(
                int organizationId)
        {
            if (!(IsOrgAdminOf(organizationId))) return Forbid();

            var result =
                await _notificationService
                    .MarkAllOrganizationNotificationsReadAsync(
                        organizationId);

            return Ok(new
            {
                success = result
            });
        }

    
        // =========================================================
        // STAFF (HRMS Phase 2): notifications addressed to the signed-in
        // staff member's own staff record. No id comes from the browser.
        // =========================================================

        [HttpGet("employee/me")]
        public async Task<IActionResult> GetMyStaffNotifications([FromQuery] NotificationQueryParameters query)
        {
            var employeeId = await CallerEmployeeIdAsync();
            if (employeeId == null) return Forbid();
            var page = Math.Max(1, query?.PageNumber ?? 1);
            var size = Math.Clamp(query?.PageSize ?? 10, 1, 100);
            var rows = _db.Notifications.AsNoTracking().Where(n => n.EmployeeId == employeeId);
            if (query?.IsRead is bool read) rows = rows.Where(n => n.IsRead == read);
            var list = await rows.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationId)
                .Skip((page - 1) * size).Take(size).ToListAsync();
            return Ok(list.Select(n => new NotificationResponseDto
            {
                NotificationId = n.NotificationId,
                Title = n.Title,
                Message = n.Message,
                NotificationType = n.NotificationType.ToString(),
                ReferenceId = n.ReferenceId,
                ReferenceType = n.ReferenceType.ToString(),
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt,
                ReadAt = n.ReadAt,
                Link = n.Link,
            }));
        }

        [HttpGet("employee/me/unread-count")]
        public async Task<IActionResult> GetMyStaffUnreadCount()
        {
            var employeeId = await CallerEmployeeIdAsync();
            if (employeeId == null) return Forbid();
            var count = await _db.Notifications.CountAsync(n => n.EmployeeId == employeeId && !n.IsRead);
            return Ok(new { count });
        }

        [HttpPut("employee/me/read-all")]
        public async Task<IActionResult> MarkAllMyStaffRead()
        {
            var employeeId = await CallerEmployeeIdAsync();
            if (employeeId == null) return Forbid();
            var unread = await _db.Notifications.Where(n => n.EmployeeId == employeeId && !n.IsRead).ToListAsync();
            var now = DateTime.UtcNow;
            foreach (var n in unread) { n.IsRead = true; n.ReadAt = now; }
            await _db.SaveChangesAsync();
            return Ok(new { success = true });
        }
    }

}
