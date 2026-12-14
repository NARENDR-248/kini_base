namespace TalentSphereAPI.DTOs.Notification

{

    public class NotificationResponseDto

    {

        public int NotificationId { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public string NotificationType { get; set; } = string.Empty;

        public int ReferenceId { get; set; }

        public string ReferenceType { get; set; } = string.Empty;

        public bool IsRead { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? ReadAt { get; set; }

        /// <summary>In-app path to open for this notification, when one was stored (optional).</summary>
        public string? Link { get; set; }

        /// <summary>
        /// Chat notifications only: the conversation to open. It is the notification's reference id, so
        /// notifications created before this field existed carry it too.
        /// </summary>
        public int? ConversationId =>
            ReferenceType == nameof(TalentSphereAPI.Enums.ReferenceType.ChatConversation) && ReferenceId > 0
                ? ReferenceId
                : null;

        /// <summary>Chat notifications only: the message that raised it (null for older notifications).</summary>
        public int? MessageId
        {
            get
            {
                if (ConversationId == null || string.IsNullOrEmpty(Link)) return null;
                var match = System.Text.RegularExpressions.Regex.Match(Link, @"[?&]messageId=(\d+)(?:&|$)");
                return match.Success && int.TryParse(match.Groups[1].Value, out var id) ? id : null;
            }
        }

    }

}
