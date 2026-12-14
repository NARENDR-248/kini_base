using TalentSphereAPI.DTOs.HR;

namespace TalentSphereAPI.Services
{
    public interface IHrAttendanceService
    {
        Task<HrAttendanceSummaryDto>
            GetSummaryAsync();

        Task<HrAttendanceOverviewDto>
            GetOverviewAsync(
                HrAttendanceOverviewQueryDto query);

        Task<HrAttendanceDistributionDto>
            GetDistributionAsync(
                DateOnly? date);

        Task<HrAttendancePagedResponse>
            GetAttendanceAsync(
                HrAttendanceFilterDto filter);

        Task<HrAttendanceRecordDto?>
            GetByIdAsync(
                int attendanceId);

        Task<HrAttendanceRecordDto>
            MarkAttendanceAsync(
                HrMarkAttendanceDto dto);

        Task<HrAttendanceRecordDto?>
            UpdateAttendanceAsync(
                int attendanceId,
                HrUpdateAttendanceDto dto);

        Task<HrEmployeeAttendanceHistoryResponse>
            GetEmployeeHistoryAsync(
                int employeeId,
                DateOnly? startDate,
                DateOnly? endDate);

        Task<byte[]>
            ExportAsync(
                HrAttendanceFilterDto filter);

        Task<HrAttendanceFiltersDto>
            GetFiltersAsync();

        /// <summary>The employee a record belongs to, within the caller's institute; null when there is no such record.</summary>
        Task<int?>
            GetAttendanceEmployeeIdAsync(
                int attendanceId);

        /// <summary>Step 6: the date of a record within the caller's institute (null when not found), for the month-lock check.</summary>
        Task<DateOnly?>
            GetAttendanceDateAsync(
                int attendanceId);
    }
}