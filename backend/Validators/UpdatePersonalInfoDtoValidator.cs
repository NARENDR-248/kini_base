using System.Text.RegularExpressions;
using FluentValidation;
using TalentSphereAPI.DTOs.EmployeeProfile;

namespace TalentSphereAPI.Validators
{
    /// <summary>
    /// Employee self-service personal information (PUT api/EmployeeProfile/personal).
    /// The mobile number is optional, but when given it must be an Indian mobile number:
    /// exactly 10 digits starting with 6-9. Spaces are ignored, as the service strips them before saving.
    /// </summary>
    public class UpdatePersonalInfoDtoValidator : AbstractValidator<UpdatePersonalInfoDto>
    {
        private static readonly Regex IndianMobile = new(@"^[6-9]\d{9}$", RegexOptions.Compiled);

        public static string NormalizeMobile(string? value) =>
            Regex.Replace(value ?? string.Empty, @"\s+", string.Empty);

        public UpdatePersonalInfoDtoValidator()
        {
            RuleFor(x => x.PhoneNumber)
                .Must(phone => IndianMobile.IsMatch(NormalizeMobile(phone)))
                .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
                .WithMessage("Enter a valid 10-digit Indian mobile number starting with 6, 7, 8 or 9.");
        }
    }
}
