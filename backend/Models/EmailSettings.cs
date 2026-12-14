namespace TalentSphereAPI.Models
{
    public class EmailSettings
    {
        public string From { get; set; } = string.Empty;
        public string SmtpServer { get; set; } = string.Empty;
        public int Port { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;

        /// <summary>
        /// QA only. When set, messages are saved as .eml files in this folder instead of being sent, and no mail
        /// server is contacted. Empty (the default, and in every shared settings file) means normal SMTP delivery.
        /// </summary>
        public string? CaptureDirectory { get; set; }
    }
}