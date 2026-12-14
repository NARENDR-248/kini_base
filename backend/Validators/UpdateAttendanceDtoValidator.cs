using FluentValidation;
using TalentSphereAPI.DTOs.Attendance;

namespace TalentSphereAPI.Validators.Attendance
{
    public class UpdateAttendanceDtoValidator
        : AbstractValidator<UpdateAttendanceDto>
    {
        public UpdateAttendanceDtoValidator()
        {
            RuleFor(x => x.Status)
                .IsInEnum();

            RuleFor(x => x.AttendanceId)
                .GreaterThan(0)
                .When(x => x.AttendanceId.HasValue);

            // Without an AttendanceId the row is found by student + class.
            RuleFor(x => x.StudentId)
                .GreaterThan(0)
                .When(x => !x.AttendanceId.HasValue)
                .WithMessage("StudentId is required.");

            RuleFor(x => x.LiveClassId)
                .GreaterThan(0)
                .When(x => !x.AttendanceId.HasValue)
                .WithMessage("LiveClassId is required.");

            RuleFor(x => x.Remarks)
                .MaximumLength(500);
        }
    }
}