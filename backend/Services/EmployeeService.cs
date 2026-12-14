
﻿using System.Linq;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Employee;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Helpers;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services.Interfaces;
using Google.Apis.Auth;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Services
{
    public class EmployeeService : IEmployeeService
    {
        private readonly IEmployeeRepository _repository;
        private readonly ApplicationDbContext? _context;
        private readonly TalentSphereAPI.Services.Staff.IStaffAccessGuard? _staffGuard;
        private readonly TalentSphereAPI.Services.StaffAttendance.IStaffSessionService? _staffSessions;
        private readonly IEmailService _emailService;
        private readonly INotificationService _notificationService;
        private readonly IJwtService _jwtService;
        private readonly IAuthRepository _authRepository;
        private readonly IConfiguration _configuration;
        public EmployeeService(
    IEmployeeRepository repository,
    IEmailService emailService,
    INotificationService notificationService,
    IJwtService jwtService,
    IAuthRepository authRepository,
    IConfiguration configuration,
    ApplicationDbContext? context = null,
    TalentSphereAPI.Services.Staff.IStaffAccessGuard? staffGuard = null,
    TalentSphereAPI.Services.StaffAttendance.IStaffSessionService? staffSessions = null)
        {
            _staffGuard = staffGuard;
            _staffSessions = staffSessions;
            _context = context;
            _repository = repository;
            _authRepository = authRepository;
            _emailService = emailService;
            _notificationService = notificationService;
            _jwtService = jwtService;
            _configuration = configuration;
        }
        public async Task<LoginResponseDto> GoogleLoginAsync(string credential)
        {
            if (string.IsNullOrWhiteSpace(credential))
                throw new UnauthorizedAccessException("Google credential is required.");

            var googleClientId = _configuration["Google:ClientId"];

            if (string.IsNullOrWhiteSpace(googleClientId))
                throw new InvalidOperationException(
                    "Google Client ID is not configured.");

            GoogleJsonWebSignature.Payload payload;

            try
            {
                var validationSettings =
                    new GoogleJsonWebSignature.ValidationSettings
                    {
                        Audience = new[] { googleClientId }
                    };

                payload = await GoogleJsonWebSignature.ValidateAsync(
                    credential,
                    validationSettings);
            }
            catch
            {
                throw new UnauthorizedAccessException(
                    "Invalid Google credential.");
            }

            var googleSubjectId = payload.Subject;
            var email = payload.Email;

            if (string.IsNullOrWhiteSpace(googleSubjectId))
                throw new UnauthorizedAccessException(
                    "Google account ID could not be verified.");

            if (string.IsNullOrWhiteSpace(email))
                throw new UnauthorizedAccessException(
                    "Google account email could not be verified.");

            if (payload.EmailVerified != true)
                throw new UnauthorizedAccessException(
                    "Google account email is not verified.");

            // 1. Try Google Subject ID first
            var employee =
                await _repository.GetByGoogleSubjectIdAsync(
                    googleSubjectId);

            // 2. If not linked yet, find employee by email
            if (employee == null)
            {
                employee =
                    await _repository.GetByEmailGlobalAsync(email);
            }

            if (employee == null)
            {
                throw new UnauthorizedAccessException(
                    "No employee is registered with this Google account email.");
            }

            // Resigned or deactivated staff cannot sign in; ON_LEAVE is still an employee and may.
            if (TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(employee.Status))
            {
                throw new UnauthorizedAccessException(
                    "Employee account is not active.");
            }

            if (!employee.UserId.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Employee account is not linked to a user account.");
            }

            
            // User is already loaded by EmployeeRepository
            var user = employee.User;

            if (user == null)
            {
                throw new UnauthorizedAccessException(
                    "Employee user account could not be found.");
            }
            if (user.OrganizationId != employee.OrganizationId)
            {
                throw new UnauthorizedAccessException(
                    "Employee organization information is invalid.");
            }

            // Link Google account on first successful login
            if (string.IsNullOrWhiteSpace(employee.GoogleSubjectId))
            {
                await _repository.LinkGoogleSubjectIdAsync(
                    employee.EmployeeId,
                    googleSubjectId);
            }
            else if (employee.GoogleSubjectId != googleSubjectId)
            {
                throw new UnauthorizedAccessException(
                    "This employee is linked to a different Google account.");
            }

            // Generate the existing TalentSphere JWT
            // HRMS Phase 1 (D8): recorded like a password sign-in (single-session switch included).
            var staffSession = _staffSessions != null && user.OrganizationId != null
                ? await _staffSessions.StartAsync(user)
                : null;
            var token = staffSession != null
                ? _jwtService.GenerateStaffToken(user.UserId, user.Email ?? employee.Email, user.Role.ToString(), user.OrganizationId, staffSession.SessionId)
                : _jwtService.GenerateToken(
                    user.UserId,
                    user.Email ?? employee.Email,
                    user.Role.ToString(),
                    user.OrganizationId);

            var employeeName =
                $"{employee.FirstName} {employee.LastName}".Trim();

            return new LoginResponseDto
            {
                Success = true,
                Message = "Google login successful.",
                Token = token,
                Role = user.Role.ToString(),
                UserId = user.UserId,
                Name = employeeName,
                Email = employee.Email,
                DeviceId = staffSession?.DeviceId,
                PreviousSessionEnded = staffSession?.PreviousSessionEnded
            };
        }
        // ==========================================
        // GET ALL
        // ==========================================

        public async Task<(
            IEnumerable<EmployeeResponseDto> Employees,
            int TotalCount)> GetAllAsync(
                EmployeeQueryParameters query)
        {
            var (employees, totalCount) =
                await _repository.GetAllAsync(query);

            var profiles = await ProfileFieldsAsync(employees.Select(x => x.EmployeeId));
            var result = employees.Select(x =>
                new EmployeeResponseDto
                {
                    JoiningDate = profiles.TryGetValue(x.EmployeeId, out var p) ? p.JoiningDate : null,
                    Designation = profiles.TryGetValue(x.EmployeeId, out var d) ? d.Designation : null,
                    EmployeeId = x.EmployeeId,
                    FirstName = x.FirstName,
                    LastName = x.LastName,
                    Email = x.Email,
                    Phone = x.Phone,
                    Role = x.Role,
                    Status = x.Status,
                    EmployeeType = x.EmployeeType,
                    ProfilePhotoUrl = x.ProfilePhotoUrl

                });

            return (result, totalCount);
        }

        // ==========================================
        // GET BY ID
        // ==========================================

        public async Task<EmployeeResponseDto?>
            GetByIdAsync(int id)
        {
            var employee =
                await _repository.GetByIdAsync(id);

            if (employee == null)
                return null;

            var profile = (await ProfileFieldsAsync(new[] { employee.EmployeeId }))
                .GetValueOrDefault(employee.EmployeeId);

            return new EmployeeResponseDto
            {
                JoiningDate = profile.JoiningDate,
                Designation = profile.Designation,
                EmployeeId = employee.EmployeeId,
                UserId = employee.UserId,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                Email = employee.Email,
                Phone = employee.Phone,
                Role = employee.Role,
                Status = employee.Status,
                EmployeeType = employee.EmployeeType,
                ProfilePhotoUrl = employee.ProfilePhotoUrl
            };
        }

        // ==========================================
        // CREATE
        // ==========================================

        public async Task<EmployeeResponseDto>
            CreateAsync(CreateEmployeeDto dto)
        {
            // ======================================
            // 1. Validate role
            // ======================================

            var roleText =
                dto.Role
                    .Trim()
                    .Replace(" ", "");

            if (!Enum.TryParse<UserRole>(
                roleText,
                true,
                out var userRole))
            {
                throw new Exception(
                    $"Invalid employee role: {dto.Role}");
            }

            if (!IsEmployeeRole(userRole))
            {
                throw new Exception(
                    $"Role '{dto.Role}' is not a valid employee role.");
            }

            // ======================================
            // 2. Validate duplicate Employee
            // ======================================

            var employeeEmailExists =
                await _repository.EmailExistsAsync(
                    dto.Email);

            if (employeeEmailExists)
            {
                throw new Exception(
                    "An employee with this email already exists in your organization.");
            }

            // ======================================
            // 3. Check User duplicate
            // ======================================

            var existingUser =
                await _authRepository
                    .GetByIdentifierAsync(dto.Email);

            if (existingUser != null)
            {
                throw new Exception(
                    "A user with this email already exists.");
            }

            // ======================================
            // 4. Generate temporary password
            // ======================================

            var temporaryPassword =
                GenerateTemporaryPassword();

            var passwordHash =
                PasswordHelper.HashPassword(
                    temporaryPassword);

            // ======================================
            // 5. Create Employee
            // ======================================

            var employee = new Employee
            {
                FirstName =
                    dto.FirstName.Trim(),

                LastName =
                    dto.LastName.Trim(),

                Email =
                    dto.Email.Trim(),

                Phone =
                    dto.Phone.Trim(),

                Role =
                    GetDisplayRole(userRole),

                Status =
                    TalentSphereAPI.Services.Staff.StaffStatus.NormalizeOrActive(dto.Status),

                EmployeeType =
                    (dto.EmployeeType ?? string.Empty).Trim(),

                PasswordHash =
                    passwordHash
            };

            // HRMS Phase 0 (B13): the Users, Employees, Mentors (for mentors) and profile rows are written in
            // one transaction: either every linked row exists or none does. No email or notification goes out
            // until the commit has succeeded.
            await using var transaction =
                _context != null && _context.Database.CurrentTransaction == null
                    ? await _context.Database.BeginTransactionAsync()
                    : null;

            try
            {
            await _repository.CreateAsync(employee);

            // ======================================
            // 6. Create Login User
            // ======================================

            var user = new User
            {
                FirstName =
                    employee.FirstName,

                LastName =
                    employee.LastName,

                Email =
                    employee.Email,

                Phone =
                    employee.Phone,

                PasswordHash =
                    passwordHash,

                Role =
                    userRole,

                OrganizationId =
                    employee.OrganizationId,

                IsEmailVerified =
                    true,

                IsPhoneVerified =
                    true,

                CreatedDate =
                    DateTime.UtcNow
            };

            await _authRepository
                .CreateUserAsync(user);

            // ======================================
            // 7. Link Employee -> User
            // ======================================

            employee.UserId =
                user.UserId;

            await _repository
                .UpdateAsync(employee);

            // Joining date / designation live on EmployeeProfiles.
            await SaveProfileFieldsAsync(employee, dto.JoiningDate, dto.Designation);

                if (transaction != null)
                    await transaction.CommitAsync();
            }
            catch
            {
                if (transaction != null)
                    await transaction.RollbackAsync();
                _context?.ChangeTracker.Clear();
                throw;
            }

            // ======================================
            // 8. Send Welcome Email (after commit)
            // ======================================

            if (userRole == UserRole.Mentor)
            {
                await _emailService
                    .SendMentorWelcomeEmailAsync(
                        employee.Email,
                        employee.FirstName,
                        employee.LastName,
                        temporaryPassword);
            }
            else
            {
                await _emailService
                    .SendEmployeeWelcomeEmailAsync(
                        employee.Email,
                        employee.FirstName,
                        employee.LastName,
                        temporaryPassword);
            }

            // ======================================
            // 9. Return Employee
            // ======================================
            var createdEmployee =
                await GetByIdAsync(
                    employee.EmployeeId);

            if (createdEmployee == null)
            {
                throw new Exception(
                    "Employee creation failed.");
            }

            // =====================================================
            // ORGANIZATION NOTIFICATION
            // =====================================================

            if (employee.Role.Equals(
                    "HR",
                    StringComparison.OrdinalIgnoreCase))
            {
                // ================================================
                // HR USER CREATED
                // ================================================

                await _notificationService
    .CreateOrganizationNotificationAsync(
        employee.OrganizationId,
        "New HR User Created",
        $"{employee.FirstName} {employee.LastName} has been added as an HR user.",
        NotificationType.HRUserCreated,
        employee.EmployeeId,
        ReferenceType.HRUser);
            }
            else if (employee.Role.Equals(
                         "Mentor",
                         StringComparison.OrdinalIgnoreCase))
            {
                // ================================================
                // MENTOR CREATED THROUGH EMPLOYEE
                // ================================================

                await _notificationService
    .CreateOrganizationNotificationAsync(
        employee.OrganizationId,
        "New Mentor Created",
        $"{employee.FirstName} {employee.LastName} has been added as a mentor.",
        NotificationType.MentorCreated,
        employee.EmployeeId,
        ReferenceType.Mentor);
            }
            else
            {
                // ================================================
                // NORMAL EMPLOYEE CREATED
                // ================================================

                await _notificationService
      .CreateOrganizationNotificationAsync(
          employee.OrganizationId,
          "New Employee Created",
          $"{employee.FirstName} {employee.LastName} has been added to your organization.",
          NotificationType.EmployeeCreated,
          employee.EmployeeId,
          ReferenceType.Employee);
            }

                return createdEmployee;
        }

        // ==========================================
        // UPDATE
        // ==========================================

        public async Task<EmployeeResponseDto?>
            UpdateAsync(
                int id,
                UpdateEmployeeDto dto)
        {
            var employee =
                await _repository
                    .GetByIdAsync(id);

            if (employee == null)
            {
                return null;
            }
            var previousStatus =
    employee.Status;

            var previousRole =
    employee.Role;

            // ======================================
            // Validate role
            // ======================================

            var roleText =
                dto.Role
                    .Trim()
                    .Replace(" ", "");

            if (!Enum.TryParse<UserRole>(
                roleText,
                true,
                out var newUserRole))
            {
                throw new Exception(
                    $"Invalid employee role: {dto.Role}");
            }

            if (!IsEmployeeRole(newUserRole))
            {
                throw new Exception(
                    $"Role '{dto.Role}' is not a valid employee role.");
            }

            // ======================================
            // Update Employee
            // ======================================

            employee.FirstName =
                dto.FirstName.Trim();

            employee.LastName =
                dto.LastName.Trim();

            employee.Email =
                dto.Email.Trim();

            employee.Phone =
                dto.Phone.Trim();

            employee.Role =
                GetDisplayRole(newUserRole);

            employee.Status =
                TalentSphereAPI.Services.Staff.StaffStatus.NormalizeOrActive(dto.Status);

            employee.EmployeeType =
                (dto.EmployeeType ?? string.Empty).Trim();

            await _repository
                .UpdateAsync(employee);

            // ======================================
            // Update linked User
            // ======================================

            if (employee.UserId.HasValue)
            {
                var user =
                    await _authRepository
                        .GetUserByIdAsync(
                            employee.UserId.Value);

                if (user != null &&
                    user.OrganizationId ==
                        employee.OrganizationId)
                {
                    user.Role =
                        newUserRole;

                    user.FirstName =
                        employee.FirstName;

                    user.LastName =
                        employee.LastName;

                    user.Email =
                        employee.Email;

                    user.Phone =
                        employee.Phone;

                    await _authRepository
                        .UpdateUserAsync(user);
                }
            }

            // HRMS Phase 0 (B3, B4): the linked mentor record (if any) follows the employee's identity and
            // status, so the mentor portal, batch lists and login all agree. Batches and courses are untouched.
            if (_context != null)
            {
                var mentors = await _context.Mentors
                    .Where(m => m.EmployeeId == employee.EmployeeId &&
                                m.OrganizationId == employee.OrganizationId &&
                                !m.IsDeleted)
                    .ToListAsync();
                foreach (var mentor in mentors)
                {
                    mentor.FirstName = employee.FirstName;
                    mentor.LastName = employee.LastName;
                    mentor.Email = employee.Email;
                    mentor.Phone = employee.Phone;
                    mentor.Status = TalentSphereAPI.Services.Staff.StaffStatus.MentorFlag(employee.Status);
                }
                if (mentors.Count > 0)
                    await _context.SaveChangesAsync();
            }

            if (employee.UserId.HasValue)
                _staffGuard?.Invalidate(employee.UserId.Value);

            // Joining date / designation live on EmployeeProfiles.
            await SaveProfileFieldsAsync(employee, dto.JoiningDate, dto.Designation);

            var updatedEmployee =
     await GetByIdAsync(id);



            // =====================================================
            // ROLE CHANGED
            // =====================================================

            if (!string.Equals(
                    previousRole,
                    employee.Role,
                    StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await _notificationService.CreateOrganizationNotificationAsync(
                        employee.OrganizationId,
                        "Employee Role Changed",
                        $"{employee.FirstName} {employee.LastName}'s role has been changed from {previousRole} to {employee.Role}.",
                        NotificationType.RoleChanged,
                        employee.EmployeeId,
                        ReferenceType.Employee);
                }
                catch
                {
                    // Employee role update is already completed.
                    // Notification failure must not undo the role update.
                }
            }

            // =====================================================
            // EMPLOYEE DEACTIVATED
            // =====================================================

            // HRMS Phase 0: the two messages were swapped (a deactivation announced "New Employee Created"
            // and every ordinary edit announced "Employee Deactivated").
            if (!TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(previousStatus) &&
                TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(employee.Status))
            {
                await _notificationService
    .CreateOrganizationNotificationAsync(
        employee.OrganizationId,
        "Employee Deactivated",
        $"{employee.FirstName} {employee.LastName} has been deactivated.",
        NotificationType.EmployeeDeactivated,
        employee.EmployeeId,
        ReferenceType.Employee);
            }
            // =====================================================
            // EMPLOYEE PROFILE UPDATED
            // =====================================================

            else
            {
                await _notificationService
    .CreateOrganizationNotificationAsync(
        employee.OrganizationId,
        "Employee Updated",
        $"{employee.FirstName} {employee.LastName}'s details were updated.",
        NotificationType.EmployeeProfileUpdated,
        employee.EmployeeId,
        ReferenceType.Employee);
            }

                return updatedEmployee;
        }

        // ==========================================
        // PROFILE FIELDS (JoiningDate, Designation)
        // Stored on EmployeeProfiles; the row is created on first use with
        // the same EmployeeCode convention as EmployeeProfileService (P{id}).
        // ==========================================

        private async Task<Dictionary<int, (DateTime? JoiningDate, string? Designation)>> ProfileFieldsAsync(IEnumerable<int> employeeIds)
        {
            var ids = employeeIds.Distinct().ToList();
            if (_context == null || ids.Count == 0)
                return new Dictionary<int, (DateTime?, string?)>();

            var rows = await _context.EmployeeProfiles
                .AsNoTracking()
                .Where(p => ids.Contains(p.EmployeeId) && !p.IsDeleted)
                .Select(p => new { p.EmployeeId, p.JoiningDate, p.Designation })
                .ToListAsync();

            return rows
                .GroupBy(r => r.EmployeeId)
                .ToDictionary(g => g.Key, g => (g.First().JoiningDate, g.First().Designation));
        }

        private async Task SaveProfileFieldsAsync(Employee employee, DateTime? joiningDate, string? designation)
        {
            designation = string.IsNullOrWhiteSpace(designation) ? null : designation.Trim();
            if (_context == null || (!joiningDate.HasValue && designation == null))
                return;

            var profile = await _context.EmployeeProfiles
                .FirstOrDefaultAsync(p => p.EmployeeId == employee.EmployeeId && p.OrganizationId == employee.OrganizationId && !p.IsDeleted);

            if (profile == null)
            {
                profile = new TalentSphereAPI.Models.EmployeeProfile.EmployeeProfile
                {
                    OrganizationId = employee.OrganizationId,
                    EmployeeId = employee.EmployeeId,
                    EmployeeCode = $"P{employee.EmployeeId}"
                };
                _context.EmployeeProfiles.Add(profile);
            }

            // Calendar date only (the form sends a date; avoid timezone shifts).
            if (joiningDate.HasValue)
                profile.JoiningDate = DateTime.SpecifyKind(joiningDate.Value.Date, DateTimeKind.Unspecified);
            if (designation != null)
                profile.Designation = designation;

            await _context.SaveChangesAsync();
        }

        // ==========================================
        // DELETE
        // ==========================================

        public async Task<bool>
    DeleteAsync(int id)
        {
            var employee =
                await _repository
                    .GetByIdAsync(id);

            if (employee == null)
            {
                return false;
            }

            var organizationId =
                employee.OrganizationId;

            var employeeName =
                $"{employee.FirstName} {employee.LastName}";

            var result =
                await _repository
                    .DeleteAsync(id);

            if (!result)
            {
                return false;
            }

            // A removed employee's open sessions end on their next request (records are kept).
            if (employee.UserId.HasValue)
                _staffGuard?.Invalidate(employee.UserId.Value);

            // =====================================================
            // ORGANIZATION NOTIFICATION
            // =====================================================

            await _notificationService
    .CreateOrganizationNotificationAsync(
        organizationId,
        "Employee Deleted",
        $"{employeeName} has been removed from your organization.",
        NotificationType.EmployeeDeleted,
        id,
        ReferenceType.Employee); 
            return true;
        }

        // ==========================================
        // VALID EMPLOYEE ROLES
        // ==========================================

        private static bool IsEmployeeRole(
            UserRole role)
        {
            return role is
                UserRole.Employee
                or UserRole.Mentor
                or UserRole.HR
                or UserRole.HRRecruiter
                or UserRole.HRExecutive
                or UserRole.OperationAssociate;
        }

        // ==========================================
        // DISPLAY ROLE
        // ==========================================

        private static string GetDisplayRole(
            UserRole role)
        {
            return role switch
            {
                UserRole.HRRecruiter =>
                    "HR Recruiter",

                UserRole.HRExecutive =>
                    "HR Executive",

                UserRole.OperationAssociate =>
                    "Operation Associate",

                _ =>
                    role.ToString()
            };
        }

        // ==========================================
        // TEMPORARY PASSWORD
        // ==========================================

        private string GenerateTemporaryPassword()
        {
            const string chars =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZ" +
                "abcdefghijklmnopqrstuvwxyz" +
                "0123456789@#$";

            var random =
                new Random();

            return new string(
                Enumerable
                    .Repeat(chars, 10)
                    .Select(s =>
                        s[random.Next(s.Length)])
                    .ToArray());
        }
    }
}
