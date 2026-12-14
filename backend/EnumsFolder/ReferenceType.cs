namespace TalentSphereAPI.Enums
{
    public enum ReferenceType
    {
        // Existing
        LiveClass = 1,
        Assessment = 2,
        Course = 3,
        Batch = 4,
        Student = 5,
        Mentor = 6,
        Invoice = 7,

        // New
        Assignment = 8,
        Employee = 9,
        HRUser = 10,
        LeaveRequest = 11,
        Attendance = 12,
        Payment = 13,
        Document = 14,
        Role = 15,
        Permission = 16,
        // Chat
        ChatConversation = 17,

        // Platform (Super Admin Phase 6)
        Organization = 30,
        Subscription = 31,
        SubscriptionPayment = 32,
        SupportTicket = 33,
        Announcement = 34,
        AttendanceCorrection = 35
    }
}