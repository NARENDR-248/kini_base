using TalentSphereAPI.Models;

namespace TalentSphereAPI.DTOs.Attendance
{
    // Body of PUT /api/Attendance. A row is identified either by AttendanceId or by
    // the (StudentId, LiveClassId) pair the attendance dialogs send; the server
    // resolves it inside the caller's organization, so these ids are lookup keys
    // only, never proof of access.
    public class UpdateAttendanceDto
    {
        public int? AttendanceId { get; set; }

        public int StudentId { get; set; }

        public int LiveClassId { get; set; }

        public AttendanceStatus Status { get; set; }

        public TimeOnly? JoinTime { get; set; }

        public TimeOnly? LeaveTime { get; set; }

        public string? Remarks { get; set; }
    }
}