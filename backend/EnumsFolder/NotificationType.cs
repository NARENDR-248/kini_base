namespace TalentSphereAPI.Enums
{
    public enum NotificationType
    {
        // =========================================================
        // EXISTING LIVE CLASS NOTIFICATIONS
        // =========================================================

        LiveClassScheduled = 1,
        LiveClassUpdated = 2,
        LiveClassCancelled = 3,
        ClassReminder = 4,
        ClassStarted = 5,
        ClassEnded = 6,
        RecordingUploaded = 7,
        InvoiceSent = 8,

        // =========================================================
        // STUDENT
        // =========================================================

        StudentEnrollmentApproved = 9,
        StudentEnrollmentRejected = 10,
        StudentAssignedToBatch = 11,

        // =========================================================
        // MENTOR
        // =========================================================

        MentorCreated = 12,
        MentorAssignedToBatch = 13,

        // =========================================================
        // EMPLOYEE
        // =========================================================

        EmployeeCreated = 14,
        EmployeeProfileUpdated = 15,
        EmployeeDeactivated = 16,
        EmployeeDeleted = 17,

        // =========================================================
        // HR
        // =========================================================

        HRUserCreated = 18,

        // =========================================================
        // LEAVE
        // =========================================================

        LeaveRequestCreated = 19,
        LeaveApproved = 20,
        LeaveRejected = 21,

        // =========================================================
        // ATTENDANCE
        // =========================================================

        AttendanceCorrectionRequested = 22,

        // =========================================================
        // COURSE
        // =========================================================

        CourseCreated = 23,
        CourseUpdated = 24,

        // =========================================================
        // BATCH
        // =========================================================

        BatchCreated = 25,
        BatchUpdated = 26,

        // =========================================================
        // ASSIGNMENT / ASSESSMENT
        // =========================================================

        AssignmentCreated = 27,
        AssessmentCreated = 28,

        // =========================================================
        // PAYMENT
        // =========================================================

        PaymentSuccessful = 29,
        PaymentFailed = 30,
        PaymentPending = 31,

        // =========================================================
        // INVOICE
        // =========================================================

        InvoiceCreated = 32,
        InvoicePaid = 33,
        InvoiceOverdue = 34,

        // =========================================================
        // DOCUMENT
        // =========================================================

        DocumentUploaded = 35,
        DocumentDeleted = 36,

        // =========================================================
        // ROLE / PERMISSION
        // =========================================================

        RoleChanged = 37,
        PermissionChanged = 38,

        // =========================================================
        // CREDENTIALS EMAIL
        // =========================================================

        CredentialsEmailSent = 39,
        CredentialsEmailFailed = 40,

        // =========================================================
        // CHAT
        // =========================================================

        ChatMessageReceived = 41,

        // =========================================================
        // PLATFORM (Super Admin Phase 6)
        // =========================================================

        OrganizationRegistered = 60,
        OrganizationPendingApproval = 61,
        OrganizationApproved = 62,
        OrganizationRejected = 63,
        SubscriptionPaymentSubmitted = 64,
        SubscriptionPaymentVerified = 65,
        SubscriptionPaymentRejected = 66,
        SubscriptionExpiring = 67,
        SubscriptionExpired = 68,
        SubscriptionRenewed = 69,
        UsageLimitReached = 70,
        SupportTicketCreated = 71,
        SupportTicketAssigned = 72,
        SupportTicketReply = 73,
        SupportTicketResolved = 74,
        PlatformAnnouncement = 75,
        PlatformMaintenance = 76,

        // HRMS Phase 2: attendance correction decisions (requests use AttendanceCorrectionRequested = 22)
        AttendanceCorrectionApproved = 77,
        AttendanceCorrectionRejected = 78
    }
}