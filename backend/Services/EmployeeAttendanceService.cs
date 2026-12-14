using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.DTOs.EmployeeAttendance;
using TalentSphereAPI.Services.Staff;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories.Interfaces;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Services
{
    public class EmployeeAttendanceService : IEmployeeAttendanceService
    {
        private readonly IEmployeeAttendanceRepository _repository;
        private readonly EmployeeIdentityService _employeeIdentityService;
        private readonly ITenantContext _tenantContext;
        private readonly DateTimeService _dateTimeService;
        private readonly INotificationService _notificationService;
        private readonly TalentSphereAPI.Services.StaffAttendance.IStaffPunchGuard? _punchGuard;
        public EmployeeAttendanceService(
            IEmployeeAttendanceRepository repository,
            EmployeeIdentityService employeeIdentityService,
            ITenantContext tenantContext,
            DateTimeService dateTimeService,
            INotificationService notificationService,
            TalentSphereAPI.Services.StaffAttendance.IStaffPunchGuard? punchGuard = null)
        {
            _punchGuard = punchGuard;
            _repository = repository;
            _employeeIdentityService = employeeIdentityService;
            _tenantContext = tenantContext;
            _dateTimeService = dateTimeService;
            _notificationService = notificationService;
        }

        // ============================================================
        // CHECK-IN
        // ============================================================

        public async Task<AttendanceResponseDto> CheckInAsync(
            CheckInDto dto)
        {
            var employee =
                await _employeeIdentityService
                    .GetCurrentEmployeeAsync();

            // HRMS Phase 0 (B4): resigned or deactivated staff cannot start attendance (the request guard
            // normally stops them earlier; this keeps the rule even if that cache is stale).
            if (StaffStatus.IsBlocked(employee.Status))
                throw new UnauthorizedAccessException(StaffStatus.BlockedMessage);

            // Server time only; nothing from the request decides the check-in time.
            var now = _dateTimeService.Now();
            var today = DateOnly.FromDateTime(now);

            var existing =
                await _repository.GetByEmployeeAndDateAsync(
                    employee.EmployeeId,
                    today,
                    employee.OrganizationId);

            if (existing != null && existing.CheckIn.HasValue)
            {
                throw new InvalidOperationException(
                    "Employee has already checked in today.");
            }

            // HRMS Phase 1 (D8, D1): the institute's network and approved-device rules, and the shift in effect today.
            // A refusal is a StaffAttendanceException (403 with a code); nothing is saved.
            var punch = _punchGuard == null ? null
                : await _punchGuard.CheckAsync(employee.OrganizationId, employee.EmployeeId, today, isCheckIn: true);

            EmployeeAttendance attendance;

            if (existing == null)
            {
                attendance = new EmployeeAttendance
                {
                    OrganizationId = employee.OrganizationId,
                    EmployeeId = employee.EmployeeId,
                    AttendanceDate = today,
                    CheckIn = now,
                    CheckOut = null,
                    WorkingHours = 0,
                    ShiftId = punch?.ShiftId,
                    CheckInDeviceId = punch?.StaffDeviceId,
                    CheckInIp = punch?.IpAddress,
                    // HRMS Phase 0 (B10): a self check-in is a present day (it used to stay "Pending" and
                    // was missed by every present count). No shift rule decides "late" in this phase.
                    Status = AttendanceDayStatus.Present
                };

                try
                {
                    await _repository.AddAsync(attendance);
                }
                catch (DbUpdateException)
                {
                    // HRMS Phase 0 (B12): two check-ins at the same moment (double click, two devices). The
                    // unique (OrganizationId, EmployeeId, AttendanceDate) index rejects the second insert;
                    // answer it like any repeated check-in instead of a server error.
                    throw new InvalidOperationException(
                        "Employee has already checked in today.");
                }
            }
            else
            {
                existing.CheckIn = now;
                existing.CheckOut = null;
                existing.WorkingHours = 0;
                existing.ShiftId = punch?.ShiftId;
                existing.CheckInDeviceId = punch?.StaffDeviceId;
                existing.CheckInIp = punch?.IpAddress;
                // A row HR created earlier without a check-in. Approved-leave rules belong to a later
                // phase, so an ON_LEAVE mark is left as HR set it.
                if (AttendanceDayStatus.Classify(existing.Status, null, null) != AttendanceDayKind.Leave)
                    existing.Status = AttendanceDayStatus.Present;

                attendance =
                    await _repository.UpdateAsync(existing);
            }

            return MapToDto(attendance);
        }

        // ============================================================
        // CHECK-OUT
        // ============================================================

        public async Task<AttendanceResponseDto> CheckOutAsync(
            CheckOutDto dto)
        {
            var employee =
                await _employeeIdentityService
                    .GetCurrentEmployeeAsync();

            var today = _dateTimeService.Today();

            var attendance =
                await _repository.GetByEmployeeAndDateAsync(
                    employee.EmployeeId,
                    today,
                    employee.OrganizationId);

            if (attendance == null)
            {
                throw new InvalidOperationException(
                    "Employee has not checked in today.");
            }

            if (!attendance.CheckIn.HasValue)
            {
                throw new InvalidOperationException(
                    "Employee has not checked in today.");
            }

            if (attendance.CheckOut.HasValue)
            {
                throw new InvalidOperationException(
                    "Employee has already checked out today.");
            }

            var checkOut = _dateTimeService.Now();

            if (checkOut < attendance.CheckIn.Value)
            {
                throw new InvalidOperationException(
                    "Check-out time cannot be before check-in time.");
            }

            // HRMS Phase 1 (D8): the approved-device rule applies to check-out too (the network list does not).
            var punch = _punchGuard == null ? null
                : await _punchGuard.CheckAsync(employee.OrganizationId, employee.EmployeeId, today, isCheckIn: false);

            attendance.CheckOut = checkOut;
            attendance.CheckOutDeviceId = punch?.StaffDeviceId;
            attendance.CheckOutIp = punch?.IpAddress;

            var duration =
                checkOut - attendance.CheckIn.Value;

            attendance.WorkingHours =
                Math.Round(
                    (decimal)duration.TotalHours,
                    2);

            await _repository.UpdateAsync(attendance);

            return MapToDto(attendance);
        }

        // ============================================================
        // MY ATTENDANCE HISTORY
        // ============================================================

        public async Task<IEnumerable<AttendanceResponseDto>>
            GetMyAttendanceAsync(
                DateOnly? fromDate = null,
                DateOnly? toDate = null)
        {
            var employee =
                await _employeeIdentityService
                    .GetCurrentEmployeeAsync();

            var filter = new AttendanceFilterDto
            {
                EmployeeId = employee.EmployeeId,
                FromDate = fromDate,
                ToDate = toDate
            };

            var attendance =
                await _repository.GetAllAsync(
                    employee.OrganizationId,
                    filter);

            return attendance.Select(MapToDto);
        }

        // ============================================================
        // ORGANIZATION ATTENDANCE
        // ============================================================

        public async Task<IEnumerable<AttendanceResponseDto>> GetAllAsync(
            AttendanceFilterDto filter)
        {
            var organizationId =
                _tenantContext.OrganizationId;

            var attendance =
                await _repository.GetAllAsync(
                    organizationId,
                    filter);

            return attendance.Select(MapToDto);
        }

        // ============================================================
        // REPORT
        // ============================================================

        public async Task<IEnumerable<EmployeeAttendanceReportDto>> GetReportAsync(
     DateOnly fromDate,
     DateOnly toDate,
     int? employeeId = null)
        {
            if (fromDate > toDate)
            {
                throw new ArgumentException(
                    "FromDate cannot be greater than ToDate.");
            }

            var organizationId =
                _tenantContext.OrganizationId;

            var data =
                await _repository.GetReportDataAsync(
                    organizationId,
                    fromDate,
                    toDate,
                    employeeId);

            return BuildReport(data.Select(MapToDto));
        }

        /// <summary>
        /// HRMS Phase 0 (B11): one report calculation for the organization report and "my report". Each row is
        /// counted once by <see cref="AttendanceDayStatus.Classify"/>; incomplete days are kept apart and never
        /// count as attended. No scheduled-day or payable-day rule is applied.
        /// </summary>
        public static List<EmployeeAttendanceReportDto> BuildReport(IEnumerable<AttendanceResponseDto> rows)
        {
            return rows
                .GroupBy(x => new { x.EmployeeId, x.EmployeeName })
                .Select(group =>
                {
                    var kinds = group
                        .Select(x => (Row: x, Kind: AttendanceDayStatus.Classify(x.Status, x.CheckIn, x.CheckOut)))
                        .ToList();
                    int Count(AttendanceDayKind k) => kinds.Count(x => x.Kind == k);

                    var completed = kinds
                        .Where(x => x.Row.CheckIn.HasValue && x.Row.CheckOut.HasValue)
                        .Select(x => x.Row.WorkingHours)
                        .ToList();

                    var present = Count(AttendanceDayKind.Present);
                    var late = Count(AttendanceDayKind.Late);

                    return new EmployeeAttendanceReportDto
                    {
                        EmployeeId = group.Key.EmployeeId,
                        EmployeeName = group.Key.EmployeeName,
                        TotalRecordedDays = kinds.Count,
                        TotalWorkingDays = kinds.Count,
                        PresentDays = present,
                        LateDays = late,
                        AbsentDays = Count(AttendanceDayKind.Absent),
                        LeaveDays = Count(AttendanceDayKind.Leave),
                        IncompleteDays = Count(AttendanceDayKind.Incomplete),
                        AttendedDays = present + late,
                        TotalWorkingHours = Math.Round(group.Sum(x => x.WorkingHours), 2),
                        AverageWorkingHours = completed.Count > 0 ? Math.Round(completed.Average(), 2) : 0,
                    };
                })
                .ToList();
        }
        // ============================================================
        // ATTENDANCE CORRECTION REQUEST
        // ============================================================

        public async Task<bool> RequestCorrectionAsync(
            AttendanceCorrectionRequestDto dto)
        {
            if (dto.EmployeeAttendanceId <= 0)
            {
                throw new ArgumentException(
                    "Invalid attendance ID.");
            }

            if (string.IsNullOrWhiteSpace(dto.Reason))
            {
                throw new ArgumentException(
                    "Correction reason is required.");
            }

            if (dto.RequestedCheckIn.HasValue &&
                dto.RequestedCheckOut.HasValue &&
                dto.RequestedCheckOut.Value <
                dto.RequestedCheckIn.Value)
            {
                throw new ArgumentException(
                    "Requested check-out cannot be before requested check-in.");
            }

            var employee =
                await _employeeIdentityService
                    .GetCurrentEmployeeAsync();

            var attendance =
                await _repository.GetByIdAsync(
                    dto.EmployeeAttendanceId,
                    employee.OrganizationId);

            if (attendance == null)
            {
                throw new KeyNotFoundException(
                    "Attendance record not found.");
            }

            if (attendance.EmployeeId != employee.EmployeeId)
            {
                throw new UnauthorizedAccessException(
                    "You can only request correction for your own attendance.");
            }

            var employeeName =
                $"{employee.FirstName} {employee.LastName}".Trim();

            var requestedCheckIn =
                dto.RequestedCheckIn.HasValue
                    ? dto.RequestedCheckIn.Value
                        .ToString("dd-MM-yyyy hh:mm tt")
                    : "No change";

            var requestedCheckOut =
                dto.RequestedCheckOut.HasValue
                    ? dto.RequestedCheckOut.Value
                        .ToString("dd-MM-yyyy hh:mm tt")
                    : "No change";

            var message =
                $"{employeeName} has requested an attendance correction " +
                $"for {attendance.AttendanceDate:dd-MM-yyyy}. " +
                $"Requested Check-In: {requestedCheckIn}. " +
                $"Requested Check-Out: {requestedCheckOut}. " +
                $"Reason: {dto.Reason.Trim()}";

            await _notificationService.CreateOrganizationNotificationAsync(
                employee.OrganizationId,
                "Attendance Correction Requested",
                message,
                NotificationType.AttendanceCorrectionRequested,
                attendance.EmployeeAttendanceId,
                ReferenceType.Attendance);

            return true;
        }
        // ============================================================
        // MAPPER
        // ============================================================

        private static AttendanceResponseDto MapToDto(
            EmployeeAttendance attendance)
        {
            return new AttendanceResponseDto
            {
                EmployeeAttendanceId =
                    attendance.EmployeeAttendanceId,

                EmployeeId =
                    attendance.EmployeeId,

                EmployeeName =
                    attendance.Employee == null
                        ? string.Empty
                        : $"{attendance.Employee.FirstName} " +
                          $"{attendance.Employee.LastName}",

                AttendanceDate =
                    attendance.AttendanceDate,

                CheckIn =
                    attendance.CheckIn,

                CheckOut =
                    attendance.CheckOut,

                WorkingHours =
                    attendance.WorkingHours,

                Status =
                    attendance.Status,

                IsLateCheckout =
                    attendance.IsLateCheckout
            };
        }
    }
}