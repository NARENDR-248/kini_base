namespace TalentSphereAPI.DTOs
{
    public class LoginResponseDto
    {
        public bool Success { get; set; }

        public string Message { get; set; } = string.Empty;

        public string Token { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        public int UserId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string? ProfilePhotoUrl { get; set; }

        /// <summary>Phase 7I (students): this browser's device id, sent back as X-Device-Id on later sign-ins.</summary>
        public string? DeviceId { get; set; }

        /// <summary>Phase 7I (students): true when this sign-in signed the account out on another device.</summary>
        public bool? PreviousSessionEnded { get; set; }
        public string Email { get; set; } = string.Empty;



    }
}