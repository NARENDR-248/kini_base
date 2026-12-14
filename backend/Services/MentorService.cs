using TalentSphereAPI.DTOs.Employee;
using TalentSphereAPI.DTOs.Mentor;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Services.Interfaces;

namespace TalentSphereAPI.Services
{
    public class MentorService : IMentorService
    {
        private readonly IMentorRepository _mentorRepository;

        private readonly IAuthRepository _authRepository;

        private readonly IEmailService _emailService;

        private readonly ITenantContext _tenantContext;
        private readonly INotificationService _notificationService;
        private readonly IEmployeeService? _employeeService;
        private readonly TalentSphereAPI.Services.Staff.IStaffAccessGuard? _staffGuard;
        public MentorService(
     IMentorRepository mentorRepository,
     IAuthRepository authRepository,
     IEmailService emailService,
     ITenantContext tenantContext,
     INotificationService notificationService,
     IEmployeeService? employeeService = null,
     TalentSphereAPI.Services.Staff.IStaffAccessGuard? staffGuard = null)
        {
            _employeeService = employeeService;
            _staffGuard = staffGuard;
            _mentorRepository =
                mentorRepository;

            _authRepository =
                authRepository;

            _emailService =
                emailService;

            _tenantContext =
                tenantContext;

            _notificationService =
                notificationService;
        }
        // =====================================================
        // GET ALL
        // =====================================================

        public async Task<(
            IEnumerable<MentorListDto> Mentors,
            int TotalCount)> GetAllAsync(
                MentorQueryParameters query)
        {
            return await _mentorRepository
                .GetAllAsync(query);
        }

        // =====================================================
        // GET BY ID
        // =====================================================

        public async Task<MentorDto?> GetByIdAsync(
            int mentorId)
        {
            return await _mentorRepository
                .GetByIdAsync(mentorId);
        }

        // HRMS Phase 0 (B3, B13): a mentor is an employee. Creation goes through the common employee workflow
        // (EmployeeService.CreateAsync), which writes the linked Users, Employees and Mentors rows in one
        // transaction, then sends the mentor welcome email and the "New Mentor Created" notification.
        public async Task<bool> CreateAsync(
    CreateMentorDto dto)
        {
            if (_employeeService == null)
                throw new InvalidOperationException("Employee service is not available.");

            await _employeeService.CreateAsync(new CreateEmployeeDto
            {
                FirstName = dto.FirstName,
                LastName = dto.LastName,
                Email = dto.Email,
                Phone = dto.Phone,
                Role = nameof(UserRole.Mentor),
                Status = dto.Status
                    ? TalentSphereAPI.Services.Staff.StaffStatus.Active
                    : TalentSphereAPI.Services.Staff.StaffStatus.Inactive,
            });

            return true;
        }

        // =====================================================
        // UPDATE
        // =====================================================

        // The repository updates the mentor, its employee record and its login together (found through
        // Mentors.EmployeeId, not by email), so an email change no longer leaves the login on the old address.
        public async Task<bool> UpdateAsync(
       int mentorId,
       UpdateMentorDto dto)
        {
            var result = await _mentorRepository
                .UpdateAsync(
                    mentorId,
                    dto);

            if (result)
                await InvalidateStaffAccessAsync(mentorId);

            return result;
        }

        public Task<int?> GetMentorIdForUserAsync(int userId) =>
            _mentorRepository.GetMentorIdForUserAsync(userId);

        public async Task<List<MentorListDto>> GetOwnListItemAsync(int mentorId, MentorQueryParameters query)
        {
            var result = await _mentorRepository.GetAllAsync(
                new MentorQueryParameters
                {
                    Search = query.Search,
                    Status = query.Status,
                    PageNumber = 1,
                    PageSize = 1,
                },
                mentorId);
            return result.Mentors.ToList();
        }

        private async Task InvalidateStaffAccessAsync(int mentorId)
        {
            if (_staffGuard == null) return;
            var userId = await _mentorRepository.GetUserIdForMentorAsync(mentorId);
            if (userId.HasValue) _staffGuard.Invalidate(userId.Value);
        }

        // =====================================================
        // DELETE
        // =====================================================

        public async Task<bool> DeleteAsync(
            int mentorId)
        {
            // Tenant validation happens
            // inside MentorRepository.
            var result = await _mentorRepository
                .DeleteAsync(mentorId);

            if (result)
                await InvalidateStaffAccessAsync(mentorId);

            return result;
        }

        // =====================================================
        // Temporary Password
        // =====================================================

        private string GenerateTemporaryPassword()
        {
            const string chars =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZ" +
                "abcdefghijklmnopqrstuvwxyz" +
                "0123456789@#$";

            var random = new Random();

            return new string(
                Enumerable
                    .Repeat(chars, 10)
                    .Select(s =>
                        s[random.Next(s.Length)])
                    .ToArray());
        }
    }
}