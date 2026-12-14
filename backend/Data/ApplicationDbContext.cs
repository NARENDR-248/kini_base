using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.EmployeeProfile;

namespace TalentSphereAPI.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }




        // Authentication Module
        public DbSet<User> Users { get; set; }

        public DbSet<Permission> Permissions { get; set; }
        public DbSet<GetInTouch> GetInTouches { get; set; }
        public DbSet<StudentSession> StudentSessions { get; set; }
        public DbSet<AssessmentAttemptEvent> AssessmentAttemptEvents { get; set; }
        public DbSet<WebsiteEnquiryFollowUp> WebsiteEnquiryFollowUps { get; set; }
        public DbSet<WebsiteEnquiryActivity> WebsiteEnquiryActivities { get; set; }
        public DbSet<StudentLoginEvent> StudentLoginEvents { get; set; }
        public DbSet<Registration> Registrations { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<EmployeePermission> EmployeePermissions { get; set; }

        public DbSet<UserPermission> UserPermissions { get; set; }
        public DbSet<OtpVerification> OtpVerifications { get; set; }
        public DbSet<BatchModuleCompletion> BatchModuleCompletions { get; set; }
        public DbSet<SuperAdmin> SuperAdmins { get; set; }
        public DbSet<PlatformAuditLog> PlatformAuditLogs { get; set; }



        // Skill Management Module
        public DbSet<Skill> Skills { get; set; }
        public DbSet<EmployeeSkill> EmployeeSkills { get; set; }
        public DbSet<Organization> Organizations { get; set; }
        public DbSet<Branch> Branches { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Team> Teams { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<Coupon> Coupons { get; set; }
        public DbSet<Mentor> Mentors { get; set; }
        public DbSet<Batch> Batches { get; set; }
        public DbSet<HrResource> HrResources { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<EmployeePerformance> EmployeePerformances { get; set; }

        // Employee self-service profile
        public DbSet<EmployeeProfile> EmployeeProfiles { get; set; }
        public DbSet<EmployeeEducation> EmployeeEducations { get; set; }
        public DbSet<EmployeeWorkExperience> EmployeeWorkExperiences { get; set; }
        public DbSet<EmployeeDocument> EmployeeDocuments { get; set; }

        public DbSet<Goal> Goals { get; set; }
        public DbSet<Course> Courses { get; set; }

        public DbSet<CourseModule> CourseModules { get; set; }

        public DbSet<CourseTopic> CourseTopics { get; set; }

        public DbSet<CourseLesson> CourseLessons { get; set; }
        public DbSet<Assessment> Assessments { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<Competency> Competencies { get; set; }
        public DbSet<RoleCompetency> RoleCompetencies { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<StudentEnrollment> StudentEnrollments { get; set; }
        public DbSet<Invoice> Invoices { get; set; }

        public DbSet<HrSettings> HrSettings { get; set; }

        public DbSet<AssessmentQuestion> AssessmentQuestions { get; set; }

        public DbSet<AssessmentOption> AssessmentOptions { get; set; }

        public DbSet<StudentAssessment> StudentAssessments { get; set; }

        public DbSet<StudentAssessmentAnswer> StudentAssessmentAnswers { get; set; }
        public DbSet<HrCalendarEvent> HrCalendarEvents { get; set; }
        public DbSet<HrAnnouncement> HrAnnouncements { get; set; }

        public DbSet<Subscription> Subscriptions { get; set; }

        // Super Admin Phase 4: platform billing (separate from student course fees)
        public DbSet<SubscriptionPlan> SubscriptionPlans { get; set; }
        public DbSet<SubscriptionOrder> SubscriptionOrders { get; set; }
        public DbSet<SubscriptionPayment> SubscriptionPayments { get; set; }
        public DbSet<SubscriptionInvoice> SubscriptionInvoices { get; set; }
        public DbSet<SubscriptionHistory> SubscriptionHistories { get; set; }
        public DbSet<SubscriptionNotification> SubscriptionNotifications { get; set; }
        public DbSet<PlatformPaymentSetting> PlatformPaymentSettings { get; set; }
        // YOUPI stage 4: each institute's own YOUPI merchant for student course fees
        public DbSet<OrganizationYoupiMerchant> OrganizationYoupiMerchants { get; set; }
        public DbSet<OrganizationWebsite> OrganizationWebsites { get; set; }
        public DbSet<OrganizationSlugRedirect> OrganizationSlugRedirects { get; set; }
        public DbSet<OrganizationTestimonial> OrganizationTestimonials { get; set; }

        // Super Admin Phase 5: features, usage limits, platform roles and permissions
        public DbSet<PlatformFeature> PlatformFeatures { get; set; }
        public DbSet<PlanFeature> PlanFeatures { get; set; }
        public DbSet<OrganizationFeatureOverride> OrganizationFeatureOverrides { get; set; }
        public DbSet<OrganizationUsageLimit> OrganizationUsageLimits { get; set; }
        public DbSet<FeatureChangeHistory> FeatureChangeHistories { get; set; }
        public DbSet<PlatformRole> PlatformRoles { get; set; }
        public DbSet<PlatformPermission> PlatformPermissions { get; set; }
        public DbSet<PlatformRolePermission> PlatformRolePermissions { get; set; }
        public DbSet<PlatformUserRole> PlatformUserRoles { get; set; }

        // Super Admin Phase 6: platform operations
        public DbSet<PlatformSupportTicket> PlatformSupportTickets { get; set; }
        public DbSet<PlatformSupportMessage> PlatformSupportMessages { get; set; }
        public DbSet<PlatformSupportAttachment> PlatformSupportAttachments { get; set; }
        public DbSet<PlatformSupportTicketHistory> PlatformSupportTicketHistory { get; set; }
        public DbSet<PlatformSupportSlaPolicy> PlatformSupportSlaPolicies { get; set; }
        public DbSet<PlatformAnnouncement> PlatformAnnouncements { get; set; }
        public DbSet<PlatformAnnouncementTarget> PlatformAnnouncementTargets { get; set; }
        public DbSet<PlatformAnnouncementRead> PlatformAnnouncementReads { get; set; }
        public DbSet<PlatformNotificationPreference> PlatformNotificationPreferences { get; set; }
        public DbSet<PlatformEmailOutbox> PlatformEmailOutbox { get; set; }
        public DbSet<PlatformSetting> PlatformSettings { get; set; }
        public DbSet<LiveClass> LiveClasses { get; set; }

        public DbSet<Attendance> Attendances { get; set; }

        public DbSet<AttendanceSession> AttendanceSessions { get; set; }
        public DbSet<EmployeeAttendance> EmployeeAttendances { get; set; }

        public DbSet<LeaveRequest> LeaveRequests { get; set; }
        public DbSet<MeetingEvent> MeetingEvents { get; set; }
        public DbSet<MeetingPlatform> MeetingPlatforms { get; set; }

        public DbSet<Notification> Notifications { get; set; }
        public DbSet<ChatConversation> ChatConversations { get; set; }
        public DbSet<ChatAttachment> ChatAttachments { get; set; }

        public DbSet<ChatMessage> ChatMessages { get; set; }

        // Public enrollment + UPI payment workflow
        // Public enrollment + UPI payments (existing CourseEnrollments workflow tables)
        public DbSet<CourseEnrollment> CourseEnrollments { get; set; }
        public DbSet<CoursePayment> CoursePayments { get; set; }
        public DbSet<EnrollmentApprovalHistory> EnrollmentApprovalHistories { get; set; }
        public DbSet<BatchAssignmentHistory> BatchAssignmentHistories { get; set; }
        public DbSet<OrganizationPaymentSetting> OrganizationPaymentSettings { get; set; }
        public DbSet<OrganizationBranding> OrganizationBrandings { get; set; }
        public DbSet<CareerProfile> CareerProfiles { get; set; }
        public DbSet<CareerGoal> CareerGoals { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewQuestionBank> InterviewQuestionBank { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewSession> InterviewSessions { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewQuestion> InterviewQuestions { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewAnswer> InterviewAnswers { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewEvaluation> InterviewEvaluations { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewReport> InterviewReports { get; set; }
        public DbSet<TalentSphereAPI.Models.Interview.InterviewMentorReview> InterviewMentorReviews { get; set; }
        // Kini AI Copilot
        public DbSet<TalentSphereAPI.Models.Assistant.AssistantConversation> AssistantConversations { get; set; }
        public DbSet<TalentSphereAPI.Models.Assistant.AssistantMessage> AssistantMessages { get; set; }

        // Institute public AI admission assistant (guests on an institute's public pages).
        public DbSet<TalentSphereAPI.Models.PublicAssistant.PublicAssistantSettings> PublicAssistantSettings { get; set; }
        public DbSet<TalentSphereAPI.Models.PublicAssistant.PublicAssistantFaq> PublicAssistantFaqs { get; set; }
        public DbSet<TalentSphereAPI.Models.PublicAssistant.PublicAssistantSession> PublicAssistantSessions { get; set; }
        public DbSet<TalentSphereAPI.Models.PublicAssistant.PublicAssistantMessage> PublicAssistantMessages { get; set; }
        // Module-based course progress
        public DbSet<TalentSphereAPI.Models.ModuleProgress.CourseSyllabusVersion> CourseSyllabusVersions { get; set; }
        public DbSet<TalentSphereAPI.Models.ModuleProgress.CourseSyllabusVersionModule> CourseSyllabusVersionModules { get; set; }
        public DbSet<TalentSphereAPI.Models.ModuleProgress.BatchModuleAssignment> BatchModuleAssignments { get; set; }
        public DbSet<TalentSphereAPI.Models.ModuleProgress.ClassCompletionReport> ClassCompletionReports { get; set; }
        public DbSet<TalentSphereAPI.Models.ModuleProgress.ClassCompletionReportTopic> ClassCompletionReportTopics { get; set; }
        public DbSet<TalentSphereAPI.Models.ModuleProgress.StudentModuleProgress> StudentModuleProgresses { get; set; }
        public DbSet<TalentSphereAPI.Models.ModuleProgress.ModuleProgressAuditLog> ModuleProgressAuditLogs { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.MentorAvailabilitySlot> MentorAvailabilitySlots { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.MentorAvailabilityException> MentorAvailabilityExceptions { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.LiveClassScheduleChange> LiveClassScheduleChanges { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.ClassSession> ClassSessions { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.TeachingPolicy> TeachingPolicies { get; set; }

        // HRMS Phase 1: shifts, work calendar, attendance policy, daily summaries, staff devices and sessions.
        public DbSet<TalentSphereAPI.Models.StaffAttendance.Shift> Shifts { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.ShiftAssignment> ShiftAssignments { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.Holiday> Holidays { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.WeeklyOffPolicy> WeeklyOffPolicies { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.EmployeeWeeklyOff> EmployeeWeeklyOffs { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendancePolicy> AttendancePolicies { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceDaySummary> AttendanceDaySummaries { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceMonthLock> AttendanceMonthLocks { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceMonthStatement> AttendanceMonthStatements { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceCorrectionRequest> AttendanceCorrectionRequests { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceCorrectionAttachment> AttendanceCorrectionAttachments { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceChangeLog> AttendanceChangeLogs { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.AttendanceMonthEvent> AttendanceMonthEvents { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.StaffDevice> StaffDevices { get; set; }
        public DbSet<TalentSphereAPI.Models.StaffAttendance.StaffSession> StaffSessions { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.ClassSessionCorrection> ClassSessionCorrections { get; set; }
        public DbSet<TalentSphereAPI.Models.CoursePlanning.MentorWorkLog> MentorWorkLogs { get; set; }
        public DbSet<PasswordSetupToken> PasswordSetupTokens { get; set; }
        public DbSet<LeaveRequestAttachment> LeaveRequestAttachments { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Super Admin Phase 1: two-step sign-in + lockout columns, platform audit log.
            modelBuilder.Entity<SuperAdmin>(entity =>
            {
                entity.Property(a => a.MfaSecretEncrypted).HasMaxLength(512);
                entity.Property(a => a.MfaEnabled).HasDefaultValue(false);
                entity.Property(a => a.FailedLoginCount).HasDefaultValue(0);
            });

            modelBuilder.Entity<PlatformAuditLog>(entity =>
            {
                entity.ToTable("PlatformAuditLogs");
                entity.HasKey(l => l.PlatformAuditLogId);
                entity.Property(l => l.ActorType).IsRequired().HasMaxLength(30);
                entity.Property(l => l.ActorEmail).HasMaxLength(256);
                entity.Property(l => l.Action).IsRequired().HasMaxLength(80);
                entity.Property(l => l.TargetType).HasMaxLength(60);
                entity.Property(l => l.TargetId).HasMaxLength(100);
                entity.Property(l => l.Details).HasMaxLength(1000);
                entity.Property(l => l.IpAddress).HasMaxLength(64);
                entity.HasIndex(l => l.CreatedAt);
                entity.HasIndex(l => new { l.Action, l.CreatedAt });
            });

            modelBuilder.Entity<User>()
                .Property(u => u.Role)
                .HasConversion<string>();

            // Phase 7I: one active student session per account, with device and sign-in history.
            modelBuilder.Entity<User>().Property(u => u.ActiveStudentSessionId).HasMaxLength(32);
            modelBuilder.Entity<StudentSession>(entity =>
            {
                entity.ToTable("student_sessions");
                entity.Property(x => x.SessionId).HasMaxLength(32).IsRequired();
                entity.HasIndex(x => x.SessionId).IsUnique();
                entity.Property(x => x.DeviceIdHash).HasMaxLength(64).IsRequired();
                entity.Property(x => x.DeviceType).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Browser).HasMaxLength(60);
                entity.Property(x => x.OperatingSystem).HasMaxLength(60);
                entity.Property(x => x.UserAgent).HasMaxLength(300);
                entity.Property(x => x.IpAddress).HasMaxLength(45);
                entity.Property(x => x.PasswordStamp).HasMaxLength(16).IsRequired();
                entity.Property(x => x.EndReason).HasMaxLength(30);
                entity.Property(x => x.EndedBy).HasMaxLength(60);
                entity.HasIndex(x => new { x.UserId, x.EndedAt });
                entity.HasIndex(x => new { x.OrganizationId, x.EndedAt, x.LastActivityAt });
                entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<StudentLoginEvent>(entity =>
            {
                entity.ToTable("student_login_events");
                entity.Property(x => x.Outcome).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Detail).HasMaxLength(40);
                entity.Property(x => x.SuspiciousReason).HasMaxLength(200);
                entity.Property(x => x.DeviceIdHash).HasMaxLength(64);
                entity.Property(x => x.DeviceType).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Browser).HasMaxLength(60);
                entity.Property(x => x.OperatingSystem).HasMaxLength(60);
                entity.Property(x => x.IpAddress).HasMaxLength(45);
                entity.HasIndex(x => new { x.UserId, x.CreatedAt });
                entity.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
                entity.HasIndex(x => new { x.OrganizationId, x.Suspicious, x.CreatedAt });
                entity.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<GetInTouch>(entity =>
            {
                entity.ToTable("get_in_touches");

                entity.Property(x => x.Name)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Email)
                    .HasMaxLength(254)
                    .IsRequired();

                entity.Property(x => x.MobileNumber)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.Property(x => x.Subject)
                    .HasMaxLength(200)
                    .IsRequired();

                entity.Property(x => x.Message)
                    .HasMaxLength(2000)
                    .IsRequired();

                entity.Property(x => x.CreatedDate).IsRequired();
                entity.HasIndex(x => x.CreatedDate);
                entity.Property(x => x.Source).HasMaxLength(30);
                entity.HasIndex(x => new { x.OrganizationId, x.Source, x.CreatedDate });
                entity.Property(x => x.Status).HasMaxLength(20).IsRequired().HasDefaultValue(EnquiryStatuses.New);
                entity.HasIndex(x => new { x.OrganizationId, x.Status, x.CreatedDate });
            });
            modelBuilder.Entity<Registration>(entity =>
            {
                entity.ToTable("registrations");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Name)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Email)
                    .HasMaxLength(254)
                    .IsRequired();

                entity.Property(x => x.MobileNumber)
                    .HasMaxLength(10)
                    .IsRequired();

                entity.Property(x => x.Qualification)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Program)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.CreatedDate).IsRequired();

                entity.HasIndex(x => x.Email).IsUnique();
            });
            // ==========================================
            // Organization / Tenant Relationships
            // ==========================================

            modelBuilder.Entity<User>()
                .HasOne(u => u.Organization)
                .WithMany(o => o.Users)
                .HasForeignKey(u => u.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Employee>()
    .HasOne(e => e.User)
    .WithMany()
    .HasForeignKey(e => e.UserId)
    .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Employee>()
    .HasIndex(e => e.UserId)
    .IsUnique();

            modelBuilder.Entity<Employee>()
                .HasOne(e => e.Organization)
                .WithMany(o => o.Employees)
                .HasForeignKey(e => e.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Mentor>()
                .HasOne(m => m.Organization)
                .WithMany(o => o.Mentors)
                .HasForeignKey(m => m.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Student>()
                .HasOne(s => s.Organization)
                .WithMany(o => o.Students)
                .HasForeignKey(s => s.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Course>()
      .HasOne(c => c.Organization)
      .WithMany(o => o.Courses)
      .HasForeignKey(c => c.OrganizationId)
      .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Batch>()
                .HasOne(b => b.Organization)
                .WithMany(o => o.Batches)
                .HasForeignKey(b => b.OrganizationId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Organization>()
    .HasIndex(x => x.GoogleSubjectId)
    .IsUnique();

            modelBuilder.Entity<Employee>()
    .HasIndex(e => e.GoogleSubjectId)
    .IsUnique()
    .HasFilter("[GoogleSubjectId] IS NOT NULL");

            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.Email);

            modelBuilder.Entity<Student>()
                .HasIndex(s => s.Email);

            modelBuilder.Entity<Organization>()
                .HasIndex(o => o.Email);

            // Super Admin Phase 2: organization lifecycle. Existing rows become Active.
            modelBuilder.Entity<Organization>(entity =>
            {
                // No EF default: the value is always written explicitly. The migration's
                // column default ('Active') only fills existing rows.
                entity.Property(o => o.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
                entity.Property(o => o.StatusReason).HasMaxLength(500);
                entity.Property(o => o.OwnerName).HasMaxLength(150);
                entity.Property(o => o.City).HasMaxLength(100);
                entity.Property(o => o.State).HasMaxLength(100);
                entity.Property(o => o.Address).HasMaxLength(500);
                entity.Property(o => o.GstNumber).HasMaxLength(20);
                entity.Property(o => o.ActivationTokenHash).HasMaxLength(64);
                entity.HasIndex(o => o.Status);
                entity.HasIndex(o => o.ActivationTokenHash);

                // Phase 3 profile fields
                entity.Property(o => o.OrganizationCode).HasMaxLength(30);
                entity.HasIndex(o => o.OrganizationCode).IsUnique();
                entity.Property(o => o.OrganizationType).HasMaxLength(60);
                entity.Property(o => o.Description).HasMaxLength(1000);
                entity.Property(o => o.AlternatePhone).HasMaxLength(20);
                entity.Property(o => o.PinCode).HasMaxLength(10);
                entity.Property(o => o.TimeZone).HasMaxLength(60).IsRequired();
                entity.Property(o => o.Currency).HasMaxLength(3).IsRequired();
            });

            // Phase 3 tenant isolation: catalog tables owned by an organization.
            modelBuilder.Entity<Skill>().HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Role>().HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Competency>().HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);

            ConfigurePlatformBilling(modelBuilder);
            ConfigureFeatureAccess(modelBuilder);
            ConfigurePlatformOperations(modelBuilder);



            modelBuilder.Entity<HrResource>(entity =>
            {
                entity.HasKey(x => x.ResourceId);

                entity.Property(x => x.Name)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.Category)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(x => x.Description)
                    .HasMaxLength(4000);

                entity.Property(x => x.FileType)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.Property(x => x.OriginalFileName)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.StoredFileName)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.StoredFilePath)
                    .HasMaxLength(1000)
                    .IsRequired();

                entity.Property(x => x.UploadedBy)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.FileSize)
                    .HasColumnType("bigint");

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.Category
                });

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.UploadedByEmployeeId
                });

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ==========================================
            // Employee Attendance
            // ==========================================

            modelBuilder.Entity<EmployeeAttendance>(entity =>
            {
                entity.HasKey(x => x.EmployeeAttendanceId);

                entity.Property(x => x.WorkingHours)
                    .HasPrecision(5, 2);

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EmployeeId,
                    x.AttendanceDate
                })
                .IsUnique();

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Employee)
                    .WithMany()
                    .HasForeignKey(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            // ==========================================
            // HR Performance
            // ==========================================

            modelBuilder.Entity<EmployeePerformance>(entity =>
            {
                entity.HasKey(x => x.PerformanceId);

                entity.Property(x => x.Period)
                    .HasMaxLength(7)
                    .IsRequired();

                entity.Property(x => x.PerformanceScore)
                    .HasPrecision(5, 2);

                entity.Property(x => x.TargetCompletion)
                    .HasPrecision(5, 2);

                entity.Property(x => x.Attendance)
                    .HasPrecision(5, 2);

                entity.Property(x => x.Notes)
                    .HasMaxLength(4000);

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EmployeeId,
                    x.Period
                });

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Employee)
                    .WithMany()
                    .HasForeignKey(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<HrSettings>(entity =>
            {
                entity.HasKey(x => x.HrSettingsId);

                entity.Property(x => x.AccentColor)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EmployeeId
                })
                .IsUnique();

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Employee)
                    .WithMany()
                    .HasForeignKey(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ==========================================
            // Leave Request
            // ==========================================

            modelBuilder.Entity<LeaveRequest>(entity =>
            {
                entity.HasKey(x => x.LeaveRequestId);

                entity.Property(x => x.Status)
                    .HasConversion<string>();

                entity.Property(x => x.LeaveType)
                    .HasMaxLength(100);

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Employee)
                    .WithMany()
                    .HasForeignKey(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EmployeeId,
                    x.StartDate,
                    x.EndDate
                });
            });

            modelBuilder.Entity<EmployeePermission>()
    .HasOne(x => x.Employee)
    .WithMany(x => x.EmployeePermissions)
    .HasForeignKey(x => x.EmployeeId)
    .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<EmployeePermission>()
                .HasOne(x => x.Permission)
                .WithMany()
                .HasForeignKey(x => x.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<EmployeePermission>()
                .HasIndex(x => new
                {
                    x.EmployeeId,
                    x.PermissionId
                })
                .IsUnique();

            // ==========================================
            // Tenant-aware indexes
            // ==========================================

            modelBuilder.Entity<Employee>()
                .HasIndex(e => new
                {
                    e.OrganizationId,
                    e.Email
                });



            // ==========================================
            // Employee Self-Service Profile
            // ==========================================

            modelBuilder.Entity<EmployeeProfile>(entity =>
            {
                entity.HasKey(x => x.EmployeeProfileId);

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EmployeeId
                }).IsUnique();

                entity.Property(x => x.AnnualCtc).HasPrecision(18, 2);
                entity.Property(x => x.BasicSalaryMonthly).HasPrecision(18, 2);
                entity.Property(x => x.HraMonthly).HasPrecision(18, 2);
                entity.Property(x => x.ConveyanceAllowanceMonthly).HasPrecision(18, 2);
                entity.Property(x => x.MedicalAllowanceMonthly).HasPrecision(18, 2);
                entity.Property(x => x.SpecialAllowanceMonthly).HasPrecision(18, 2);
                entity.Property(x => x.EmployeePfMonthly).HasPrecision(18, 2);
                entity.Property(x => x.EmployerPfMonthly).HasPrecision(18, 2);
                entity.Property(x => x.ProfessionalTaxMonthly).HasPrecision(18, 2);
                entity.Property(x => x.TdsMonthly).HasPrecision(18, 2);
                entity.Property(x => x.OtherDeductionMonthly).HasPrecision(18, 2);

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Employee)
                    .WithMany()
                    .HasForeignKey(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Department)
                    .WithMany()
                    .HasForeignKey(x => x.DepartmentId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<EmployeeEducation>(entity =>
            {
                entity.HasKey(x => x.EmployeeEducationId);
                entity.Property(x => x.Percentage).HasPrecision(5, 2);
                entity.HasIndex(x => new { x.OrganizationId, x.EmployeeProfileId });

                entity.HasOne(x => x.EmployeeProfile)
                    .WithMany(x => x.Educations)
                    .HasForeignKey(x => x.EmployeeProfileId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<EmployeeWorkExperience>(entity =>
            {
                entity.HasKey(x => x.EmployeeWorkExperienceId);
                entity.Property(x => x.YearsOfExperience).HasPrecision(6, 2);
                entity.HasIndex(x => new { x.OrganizationId, x.EmployeeProfileId });

                entity.HasOne(x => x.EmployeeProfile)
                    .WithMany(x => x.Experiences)
                    .HasForeignKey(x => x.EmployeeProfileId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<EmployeeDocument>(entity =>
            {
                entity.HasKey(x => x.EmployeeDocumentId);
                entity.Property(x => x.FileSize).HasColumnType("bigint");
                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EmployeeProfileId,
                    x.DocumentType
                });

                entity.HasOne(x => x.EmployeeProfile)
                    .WithMany(x => x.Documents)
                    .HasForeignKey(x => x.EmployeeProfileId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Mentor>()
                .HasIndex(m => new
                {
                    m.OrganizationId,
                    m.Email
                });

            modelBuilder.Entity<Student>()
                .HasIndex(s => new
                {
                    s.OrganizationId,
                    s.Email
                });

            modelBuilder.Entity<Course>()
                .HasIndex(c => new
                {
                    c.OrganizationId,
                    c.CourseName
                });

            modelBuilder.Entity<Batch>()
                .HasIndex(b => new
                {
                    b.OrganizationId,
                    b.BatchName
                });

            modelBuilder.Entity<Subscription>()
            .HasOne(s => s.Organization)
            .WithMany(o => o.Subscriptions)
            .HasForeignKey(s => s.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Student>()
     .HasOne(s => s.Batch)
     .WithMany(b => b.Students)
     .HasForeignKey(s => s.BatchId)
     .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Student>()
    .HasOne(s => s.Course)
    .WithMany()
    .HasForeignKey(s => s.CourseId)
    .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HrAnnouncement>(entity =>
            {
                entity.HasKey(x => x.AnnouncementId);

                entity.Property(x => x.Title)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.Content)
                    .IsRequired();

                entity.Property(x => x.Audience)
                    .HasMaxLength(50);

                entity.Property(x => x.Status)
                    .HasMaxLength(50);

                entity.Property(x => x.CreatedBy)
                    .HasMaxLength(255);

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.PublishDate
                });

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.Status
                });

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ==========================================
            // Role Permission Configuration
            // ==========================================

            modelBuilder.Entity<RolePermission>()
     .Property(x => x.Role)
     .HasConversion<string>();

            modelBuilder.Entity<RolePermission>()
                .HasOne(x => x.Permission)
                .WithMany(x => x.RolePermissions)
                .HasForeignKey(x => x.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolePermission>()
                .HasOne(x => x.Organization)
                .WithMany()
                .HasForeignKey(x => x.OrganizationId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================================
            // IMPORTANT:
            //
            // One permission per:
            //
            // Organization + Role + Module
            //
            // OrganizationId = NULL means platform default.
            // OrganizationId = value means organization-specific.
            //
            // ============================================================

            modelBuilder.Entity<RolePermission>()
                .HasIndex(x => new
                {
                    x.OrganizationId,
                    x.Role,
                    x.PermissionId
                })
                .IsUnique();

            modelBuilder.Entity<Course>()
    .Property(c => c.Price)
    .HasPrecision(18, 2);

            modelBuilder.Entity<Mentor>()
    .HasOne<Employee>()
    .WithMany()
    .HasForeignKey(m => m.EmployeeId)
    .OnDelete(DeleteBehavior.Restrict);





            modelBuilder.Entity<Goal>()

                 .HasOne(g => g.Owner)

                 .WithMany()

                 .HasForeignKey(g => g.OwnerId)

                 .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RoleCompetency>()

           .HasOne(rc => rc.Role)

            .WithMany(r => r.RoleCompetencies)

            .HasForeignKey(rc => rc.RoleId);

            modelBuilder.Entity<RoleCompetency>()

                .HasOne(rc => rc.Competency)

                .WithMany()

                .HasForeignKey(rc => rc.CompetencyId);







            modelBuilder.Entity<Batch>()
 .HasOne(b => b.Course)
 .WithMany(c => c.Batches)
 .HasForeignKey(b => b.CourseId)
 .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Batch>()
                .HasOne(b => b.Mentor)
                .WithMany(m => m.Batches)
                .HasForeignKey(b => b.MentorId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Coupon>()
                .Property(c => c.DiscountPercentage)
                .HasPrecision(5, 2);

            modelBuilder.Entity<Coupon>()
                .Property(c => c.DiscountAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Order>()
                .Property(o => o.Amount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Order>()
                .Property(o => o.Discount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Order>()
                .Property(o => o.FinalAmount)
                .HasPrecision(18, 2);



            modelBuilder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Student>()
    .Property(s => s.Attendance)
    .HasPrecision(5, 2);
            modelBuilder.Entity<Student>()
    .HasIndex(s => s.GoogleSubjectId)
    .IsUnique();

            modelBuilder.Entity<Subscription>()
    .Property(s => s.Price)
    .HasColumnType("decimal(18,2)");





            modelBuilder.Entity<Attendance>(entity =>
            {
                entity.HasKey(a => a.AttendanceId);

                entity.Property(a => a.Status)
                      .HasConversion<string>();



                entity.HasIndex(a => new
                {
                    a.StudentId,
                    a.LiveClassId
                }).IsUnique();

                entity.HasOne(a => a.Student)
                      .WithMany()
                      .HasForeignKey(a => a.StudentId)
                      .OnDelete(DeleteBehavior.Restrict);

                modelBuilder.Entity<Attendance>()
    .HasMany(a => a.Sessions)
    .WithOne(s => s.Attendance)
    .HasForeignKey(s => s.AttendanceId)
    .OnDelete(DeleteBehavior.Cascade);





                entity.HasOne(a => a.LiveClass)
                      .WithMany(l => l.Attendances)
                      .HasForeignKey(a => a.LiveClassId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<Attendance>()
    .Property(a => a.AttendancePercentage)
    .HasPrecision(5, 2);

            modelBuilder.Entity<AttendanceSession>(entity =>
            {
                entity.HasKey(x => x.AttendanceSessionId);

                entity.HasOne(x => x.Attendance)
                      .WithMany(a => a.Sessions)
                      .HasForeignKey(x => x.AttendanceId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.Property(x => x.MeetingParticipantId)
                      .HasMaxLength(200);
            });

            // ==========================================
            // COURSE SYLLABUS
            // Course -> Module -> Topic -> Lesson
            // ==========================================

            modelBuilder.Entity<CourseModule>()
                .HasOne(x => x.Course)
                .WithMany(x => x.Modules)
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CourseTopic>()
                .HasOne(x => x.Module)
                .WithMany(x => x.Topics)
                .HasForeignKey(x => x.ModuleId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CourseLesson>()
                .HasOne(x => x.Topic)
                .WithMany(x => x.Lessons)
                .HasForeignKey(x => x.TopicId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LiveClass>()
    .HasOne<CourseModule>()
    .WithMany()
    .HasForeignKey(x => x.ModuleId)
    .OnDelete(DeleteBehavior.Restrict);

            // ===========================
            // MeetingEvent Configuration
            // ===========================
            modelBuilder.Entity<MeetingEvent>(entity =>
            {
                entity.HasKey(x => x.MeetingEventId);

                // unique provider event ID
                entity.Property(x => x.EventId)
                    .HasMaxLength(200)
                    .IsRequired(false);


                // Prevent duplicate meeting events.
                entity.HasIndex(x => x.EventId)
                    .IsUnique();

                entity.Property(x => x.MeetingId)
                    .HasMaxLength(100);
                    

                entity.Property(x => x.ParticipantId)
                    .HasMaxLength(200);

                entity.Property(x => x.ParticipantEmail)
                    .HasMaxLength(150);

                entity.Property(x => x.ParticipantName)
                    .HasMaxLength(200);

                entity.Property(x => x.EventType)
                    .HasConversion<string>()
                    .IsRequired();

                entity.HasOne<LiveClass>()
                    .WithMany()
                    .HasForeignKey(x => x.LiveClassId)
                    .OnDelete(DeleteBehavior.Cascade);

                // Query performance indexes
                entity.HasIndex(x => x.LiveClassId);

                entity.HasIndex(x => x.MeetingId);

                entity.HasIndex(x => x.IsProcessed);

                entity.HasIndex(x => new
                {
                    x.LiveClassId,
                    x.IsProcessed
                });
            });
            // =========================================================
            // NOTIFICATION CONFIGURATION
            // =========================================================

            // Organization
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Organization)
                .WithMany(o => o.Notifications)
                .HasForeignKey(n => n.OrganizationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Student
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Student)
                .WithMany(s => s.Notifications)
                .HasForeignKey(n => n.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            // Mentor
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Mentor)
                .WithMany(m => m.Notifications)
                .HasForeignKey(n => n.MentorId)
                .OnDelete(DeleteBehavior.NoAction);

            // Mentor who created notification
            modelBuilder.Entity<Notification>()
                .HasOne(n => n.CreatedByMentor)
                .WithMany(m => m.CreatedNotifications)
                .HasForeignKey(n => n.CreatedByMentorId)
                .OnDelete(DeleteBehavior.NoAction);

            // Index for fast organization notification lookup
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new
                {
                    n.OrganizationId,
                    n.CreatedAt
                });

            // Index for unread notifications
            modelBuilder.Entity<Notification>()
                .HasIndex(n => new
                {
                    n.OrganizationId,
                    n.IsRead
                });



            // ==========================================
            // INVOICE MODULE
            // ==========================================
            modelBuilder.Entity<Invoice>(entity =>
            {
                entity.HasKey(i => i.InvoiceId);

                // =====================================================
                // ORGANIZATION
                // =====================================================

                entity.HasOne(i => i.Organization)
                    .WithMany()
                    .HasForeignKey(i => i.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                // =====================================================
                // STUDENT
                // =====================================================

                entity.HasOne(i => i.Student)
                    .WithMany()
                    .HasForeignKey(i => i.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);

                // =====================================================
                // COURSE
                // =====================================================

                entity.HasOne(i => i.Course)
                    .WithMany()
                    .HasForeignKey(i => i.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);

                // =====================================================
                // INVOICE NUMBER
                // =====================================================

                entity.Property(i => i.InvoiceNumber)
                    .HasMaxLength(50)
                    .IsRequired();

                // =====================================================
                // NEW INVOICE FIELDS
                // =====================================================

                entity.Property(i => i.BillingAddress)
                    .HasMaxLength(1000);

                entity.Property(i => i.PlaceOfSupply)
                    .HasMaxLength(100);

                entity.Property(i => i.Currency)
                    .HasMaxLength(3)
                    .IsRequired();

                entity.Property(i => i.TaxType)
                    .HasConversion<string>()
                    .HasMaxLength(30);

                // =====================================================
                // UNIQUE INVOICE NUMBER PER ORGANIZATION
                // =====================================================

                entity.HasIndex(i => new
                {
                    i.OrganizationId,
                    i.InvoiceNumber
                })
                .IsUnique();

                // =====================================================
                // AMOUNTS
                // =====================================================

                entity.Property(i => i.SubTotal)
                    .HasColumnType("decimal(18,2)");

                entity.Property(i => i.DiscountAmount)
                    .HasColumnType("decimal(18,2)");

                entity.Property(i => i.TaxableAmount)
                    .HasColumnType("decimal(18,2)");

                entity.Property(i => i.TaxPercentage)
                    .HasColumnType("decimal(5,2)");

                entity.Property(i => i.TaxAmount)
                    .HasColumnType("decimal(18,2)");

                entity.Property(i => i.TotalAmount)
                    .HasColumnType("decimal(18,2)");

                entity.Property(i => i.PaidAmount)
                    .HasColumnType("decimal(18,2)");

                entity.Property(i => i.BalanceAmount)
                    .HasColumnType("decimal(18,2)");
            
            // --------------------------------------
            // Enum stored as string
            // --------------------------------------

            entity.Property(i => i.Status)
                    .HasConversion<string>();

                // --------------------------------------
                // Soft delete
                // --------------------------------------

                entity.HasIndex(i => new
                {
                    i.OrganizationId,
                    i.IsDeleted
                });
            });


            modelBuilder.Entity<StudentEnrollment>(entity =>
            {
                entity.HasKey(e => e.EnrollmentId);

                entity.Property(e => e.EnrolledAt)
                    .HasColumnType("datetime(6)");

                entity.Property(e => e.EndedAt)
                    .HasColumnType("datetime(6)");

                entity.Property(e => e.ActiveCourseId)
                    .HasComputedColumnSql(
                        "CASE WHEN `IsActive` = 1 THEN `CourseId` ELSE NULL END",
                        stored: true);

                entity.HasIndex(e => new
                {
                    e.OrganizationId,
                    e.StudentId,
                    e.ActiveCourseId
                })
                    .IsUnique()
                    .HasDatabaseName("UX_StudentEnrollments_ActiveCourse");

                entity.HasIndex(e => new
                {
                    e.OrganizationId,
                    e.BatchId,
                    e.IsActive
                });

                entity.HasOne(e => e.Organization)
                    .WithMany()
                    .HasForeignKey(e => e.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Student)
                    .WithMany()
                    .HasForeignKey(e => e.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Course)
                    .WithMany()
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(e => e.Batch)
                    .WithMany()
                    .HasForeignKey(e => e.BatchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            // =========================================================
            // CHAT CONVERSATION
            // =========================================================

            modelBuilder.Entity<ChatConversation>(entity =>
            {
                entity.HasKey(x => x.ConversationId);

                entity.Property(x => x.CreatedAt)
                    .IsRequired();

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Mentor)
                    .WithMany()
                    .HasForeignKey(x => x.MentorId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);

                // One conversation per Mentor + Student
                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.MentorId,
                    x.StudentId
                })
                .IsUnique();
            });

            // =========================================================
            // CHAT MESSAGE
            // =========================================================

            modelBuilder.Entity<ChatMessage>(entity =>
            {
                entity.HasKey(x => x.MessageId);

                entity.Property(x => x.SenderType)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.Property(x => x.Message)
                    .HasMaxLength(5000)
                    .IsRequired();

                entity.HasOne(x => x.Conversation)
                    .WithMany(x => x.Messages)
                    .HasForeignKey(x => x.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => x.ConversationId);

                entity.HasIndex(x => x.SentAt);
            });

            // =========================================================
            // CHAT ATTACHMENT
            // =========================================================

            modelBuilder.Entity<ChatAttachment>(entity =>
            {
                entity.HasKey(x => x.AttachmentId);

                entity.Property(x => x.OriginalFileName)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.StoredFileName)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.FileType)
                    .HasMaxLength(150)
                    .IsRequired();

                entity.Property(x => x.StoragePath)
                    .HasMaxLength(1000)
                    .IsRequired();

                entity.Property(x => x.UploadedByType)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.HasOne(x => x.Conversation)
                    .WithMany()
                    .HasForeignKey(x => x.ConversationId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Message)
                    .WithOne(x => x.Attachment)
                    .HasForeignKey<ChatMessage>(
                        x => x.AttachmentId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(x => x.ConversationId);

                entity.HasIndex(x => x.MessageId);

                entity.HasIndex(x => x.UploadedBy);
            });

            // ==============================
            // Assessment Module
            // ==============================

            modelBuilder.Entity<Assessment>()
     .HasOne(a => a.Course)
     .WithMany(c => c.Assessments)
     .HasForeignKey(a => a.CourseId)
     .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Assessment>()
                .HasOne(a => a.Batch)
                .WithMany(b => b.Assessments)
                .HasForeignKey(a => a.BatchId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AssessmentQuestion>()
                .HasOne(q => q.Assessment)
                .WithMany(a => a.Questions)
                .HasForeignKey(q => q.AssessmentId);

            modelBuilder.Entity<AssessmentOption>()
                .HasOne(o => o.Question)
                .WithMany(q => q.Options)
                .HasForeignKey(o => o.QuestionId);

            modelBuilder.Entity<StudentAssessment>()
                .HasOne(sa => sa.Assessment)
                .WithMany(a => a.StudentAssessments)
                .HasForeignKey(sa => sa.AssessmentId);

            modelBuilder.Entity<StudentAssessment>()
                .HasOne(sa => sa.Student)
                .WithMany()
                .HasForeignKey(sa => sa.StudentId);

            modelBuilder.Entity<StudentAssessmentAnswer>()
                .HasOne(a => a.StudentAssessment)
                .WithMany(sa => sa.Answers)
                .HasForeignKey(a => a.StudentAssessmentId);

            modelBuilder.Entity<StudentAssessmentAnswer>()
                .HasOne(a => a.Question)
                .WithMany()
                .HasForeignKey(a => a.QuestionId);
            modelBuilder.Entity<StudentAssessment>()
    .Property(x => x.Score)
    .HasPrecision(18, 2);

            modelBuilder.Entity<StudentAssessment>()
                .Property(x => x.Percentage)
                .HasPrecision(5, 2);

            modelBuilder.Entity<StudentAssessmentAnswer>()
                .Property(x => x.MarksAwarded)
                .HasPrecision(18, 2);
            modelBuilder.Entity<StudentAssessmentAnswer>()
    .HasOne(a => a.StudentAssessment)
    .WithMany(sa => sa.Answers)
    .HasForeignKey(a => a.StudentAssessmentId)
    .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<StudentAssessmentAnswer>()
                .HasOne(a => a.Question)
                .WithMany()
                .HasForeignKey(a => a.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);

            // Phase 7D: enquiry assignment, follow-ups and history.
            modelBuilder.Entity<GetInTouch>(entity =>
            {
                entity.Property(x => x.AssignedBy).HasMaxLength(60);
                entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.AssignedEmployeeId).OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(x => new { x.OrganizationId, x.AssignedEmployeeId, x.CreatedDate });
                entity.HasIndex(x => new { x.OrganizationId, x.NextFollowUpAt });
                // Phase 7G
                entity.Property(x => x.ConversionStartedBy).HasMaxLength(60);
                entity.HasOne<Course>().WithMany().HasForeignKey(x => x.ConversionCourseId).OnDelete(DeleteBehavior.SetNull);
                entity.HasOne<CourseEnrollment>().WithMany().HasForeignKey(x => x.CourseEnrollmentId).OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(x => x.CourseEnrollmentId).IsUnique();
                entity.HasIndex(x => new { x.OrganizationId, x.ConvertedAt });
            });
            modelBuilder.Entity<WebsiteEnquiryFollowUp>(entity =>
            {
                entity.ToTable("website_enquiry_follow_ups");
                entity.Property(x => x.Note).HasMaxLength(1000).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(20).IsRequired();
                entity.Property(x => x.Outcome).HasMaxLength(1000);
                entity.Property(x => x.CreatedBy).HasMaxLength(60).IsRequired();
                entity.Property(x => x.CreatedByName).HasMaxLength(150);
                entity.Property(x => x.ClosedBy).HasMaxLength(60);
                entity.Property(x => x.ClosedByName).HasMaxLength(150);
                entity.HasIndex(x => new { x.EnquiryId, x.Status, x.DueAt });
                entity.HasIndex(x => new { x.OrganizationId, x.Status, x.DueAt });
                entity.HasOne<GetInTouch>().WithMany().HasForeignKey(x => x.EnquiryId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<WebsiteEnquiryActivity>(entity =>
            {
                entity.ToTable("website_enquiry_activities");
                entity.Property(x => x.Type).HasMaxLength(30).IsRequired();
                entity.Property(x => x.FromValue).HasMaxLength(150);
                entity.Property(x => x.ToValue).HasMaxLength(150);
                entity.Property(x => x.Note).HasMaxLength(1000);
                entity.Property(x => x.Actor).HasMaxLength(60).IsRequired();
                entity.Property(x => x.ActorName).HasMaxLength(150);
                entity.HasIndex(x => new { x.EnquiryId, x.CreatedAt });
                entity.HasOne<GetInTouch>().WithMany().HasForeignKey(x => x.EnquiryId).OnDelete(DeleteBehavior.Cascade);
            });

            // Phase 7J: exam security.
            modelBuilder.Entity<Assessment>().Property(x => x.SuspiciousThreshold).HasDefaultValue(5);
            modelBuilder.Entity<StudentAssessment>(entity =>
            {
                entity.Property(x => x.AttemptNo).HasDefaultValue(1);
                entity.Property(x => x.SubmittedBy).HasMaxLength(20);
                entity.Property(x => x.SessionId).HasMaxLength(32);
                entity.Property(x => x.ReviewStatus).HasMaxLength(20).IsRequired().HasDefaultValue("None");
                entity.Property(x => x.ReviewNote).HasMaxLength(500);
                entity.Property(x => x.ReviewedBy).HasMaxLength(60);
                // One in-progress attempt per student per exam: ActiveMarker is 1 only while InProgress (NULLs never clash).
                entity.HasIndex(x => new { x.StudentId, x.AssessmentId, x.ActiveMarker }).IsUnique();
                entity.HasIndex(x => new { x.Status, x.DeadlineAt });
            });
            modelBuilder.Entity<StudentAssessmentAnswer>().HasIndex(x => new { x.StudentAssessmentId, x.QuestionId }).IsUnique();
            modelBuilder.Entity<AssessmentAttemptEvent>(entity =>
            {
                entity.ToTable("assessment_attempt_events");
                entity.Property(x => x.Type).HasMaxLength(30).IsRequired();
                entity.Property(x => x.Detail).HasMaxLength(200);
                entity.HasIndex(x => new { x.StudentAssessmentId, x.OccurredAt });
                entity.HasIndex(x => new { x.OrganizationId, x.OccurredAt });
                entity.HasOne<StudentAssessment>().WithMany().HasForeignKey(x => x.StudentAssessmentId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<HrCalendarEvent>(entity =>
            {
                entity.HasKey(x => x.EventId);

                entity.Property(x => x.EventType)
                    .HasMaxLength(20)
                    .IsRequired();

                entity.Property(x => x.Title)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(x => x.Description)
                    .HasMaxLength(4000);

                entity.Property(x => x.Location)
                    .HasMaxLength(255);

                entity.Property(x => x.MeetingLink)
                    .HasMaxLength(2000);

                entity.Property(x => x.Color)
                    .HasMaxLength(100);

                entity.Property(x => x.CreatedBy)
                    .HasMaxLength(255);

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.StartDateTime
                });

                entity.HasIndex(x => new
                {
                    x.OrganizationId,
                    x.EventType
                });

                entity.HasOne(x => x.Organization)
                    .WithMany()
                    .HasForeignKey(x => x.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Course)
                    .WithMany()
                    .HasForeignKey(x => x.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Batch)
                    .WithMany()
                    .HasForeignKey(x => x.BatchId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Employee)
                    .WithMany()
                    .HasForeignKey(x => x.EmployeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<BatchModuleCompletion>(entity =>
            {
                entity.HasKey(x => x.BatchModuleCompletionId);

                entity.HasIndex(x => new
                {
                    x.BatchId,
                    x.ModuleId
                }).IsUnique();

                entity.Property(x => x.Notes)
                    .HasMaxLength(1000);

                entity.HasOne<Batch>()
                    .WithMany()
                    .HasForeignKey(x => x.BatchId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<Course>()
                    .WithMany()
                    .HasForeignKey(x => x.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne<CourseModule>()
                    .WithMany()
                    .HasForeignKey(x => x.ModuleId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ==========================================
            // Permission Modules
            // ==========================================

            modelBuilder.Entity<Permission>().HasData(

                new Permission
                {
                    PermissionId = 1,
                    Module = "Dashboard",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 2,
                    Module = "Employees",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 3,
                    Module = "Courses",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 4,
                    Module = "Batches",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 5,
                    Module = "Attendance",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 6,
                    Module = "Assessments",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 7,
                    Module = "Reports",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 8,
                    Module = "LiveClass",
                    IsActive = true
                },

                new Permission
                {
                    PermissionId = 9,
                    Module = "EmployeeProfile",
                    IsActive = true
                },
                
new Permission
{
    PermissionId = 10,
    Module = "Students",
    IsActive = true
},
new Permission
{
    PermissionId = 11,
    Module = "Leave Management",
    IsActive = true
},
new Permission
{
    PermissionId = 12,
    Module = "Performance",
    IsActive = true
},
new Permission
{
    PermissionId = 13,
    Module = "Resources",
    IsActive = true
},
new Permission
{
    PermissionId = 14,
    Module = "Announcements",
    IsActive = true
},
new Permission
{
    PermissionId = 15,
    Module = "Settings",
    IsActive = true
},


new Permission
{
    PermissionId = 17,
    Module = "Calendar",
    IsActive = true
}




            );
            // ==========================================
            // Default Role Permissions
            // ==========================================

            modelBuilder.Entity<RolePermission>().HasData(

                // =====================================================
                // SuperAdmin
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 1,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 2,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 2,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 3,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 4,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 5,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 6,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 7,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 7,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },


                // =====================================================
                // HR
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 8,
                    Role = UserRole.HR,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 9,
                    Role = UserRole.HR,
                    PermissionId = 2,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 10,
                    Role = UserRole.HR,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 11,
                    Role = UserRole.HR,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 12,
                    Role = UserRole.HR,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 13,
                    Role = UserRole.HR,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 14,
                    Role = UserRole.HR,
                    PermissionId = 7,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },
               new RolePermission
               {
                   RolePermissionId = 15,
                   Role = UserRole.HR,
                   PermissionId = 11,
                   CanView = true,
                   CanAdd = true,
                   CanEdit = true,
                   CanDelete = false,
                   CanAccess = true
               },

// =====================================================
// HRRecruiter - default permissions
// =====================================================

new RolePermission
{
    RolePermissionId = 89,
    Role = UserRole.HRRecruiter,
    PermissionId = 1,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 90,
    Role = UserRole.HRRecruiter,
    PermissionId = 2,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 91,
    Role = UserRole.HRRecruiter,
    PermissionId = 3,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 92,
    Role = UserRole.HRRecruiter,
    PermissionId = 4,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 93,
    Role = UserRole.HRRecruiter,
    PermissionId = 5,
    CanView = true,
    CanAdd = false,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 94,
    Role = UserRole.HRRecruiter,
    PermissionId = 6,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 95,
    Role = UserRole.HRRecruiter,
    PermissionId = 7,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 96,
    Role = UserRole.HRRecruiter,
    PermissionId = 8,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 97,
    Role = UserRole.HRRecruiter,
    PermissionId = 9,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},



// =====================================================
// HRExecutive - default permissions
// =====================================================

new RolePermission
{
    RolePermissionId = 98,
    Role = UserRole.HRExecutive,
    PermissionId = 1,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 99,
    Role = UserRole.HRExecutive,
    PermissionId = 2,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 100,
    Role = UserRole.HRExecutive,
    PermissionId = 3,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 101,
    Role = UserRole.HRExecutive,
    PermissionId = 4,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 102,
    Role = UserRole.HRExecutive,
    PermissionId = 5,
    CanView = true,
    CanAdd = false,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 103,
    Role = UserRole.HRExecutive,
    PermissionId = 6,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 104,
    Role = UserRole.HRExecutive,
    PermissionId = 7,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 105,
    Role = UserRole.HRExecutive,
    PermissionId = 8,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 106,
    Role = UserRole.HRExecutive,
    PermissionId = 9,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},


                // =====================================================
                // OPERATION ASSOCIATE
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 71,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 72,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 2,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 73,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 74,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 75,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 76,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 77,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 7,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },


                // =====================================================
                // MENTOR
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 22,
                    Role = UserRole.Mentor,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 23,
                    Role = UserRole.Mentor,
                    PermissionId = 2,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = false
                },

                new RolePermission
                {
                    RolePermissionId = 24,
                    Role = UserRole.Mentor,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 25,
                    Role = UserRole.Mentor,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 26,
                    Role = UserRole.Mentor,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 27,
                    Role = UserRole.Mentor,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 28,
                    Role = UserRole.Mentor,
                    PermissionId = 7,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },


                // =====================================================
                // EMPLOYEE
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 29,
                    Role = UserRole.Employee,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 30,
                    Role = UserRole.Employee,
                    PermissionId = 2,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = false
                },

                new RolePermission
                {
                    RolePermissionId = 31,
                    Role = UserRole.Employee,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 32,
                    Role = UserRole.Employee,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 33,
                    Role = UserRole.Employee,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 34,
                    Role = UserRole.Employee,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 35,
                    Role = UserRole.Employee,
                    PermissionId = 7,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = false
                },


                // =====================================================
                // ORGANIZATION
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 36,
                    Role = UserRole.Organization,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 37,
                    Role = UserRole.Organization,
                    PermissionId = 2,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 38,
                    Role = UserRole.Organization,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 39,
                    Role = UserRole.Organization,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 40,
                    Role = UserRole.Organization,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 41,
                    Role = UserRole.Organization,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 42,
                    Role = UserRole.Organization,
                    PermissionId = 7,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },


                // =====================================================
                // STUDENT
                // =====================================================

                new RolePermission
                {
                    RolePermissionId = 43,
                    Role = UserRole.Student,
                    PermissionId = 1,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 44,
                    Role = UserRole.Student,
                    PermissionId = 2,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = false
                },

                new RolePermission
                {
                    RolePermissionId = 45,
                    Role = UserRole.Student,
                    PermissionId = 3,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 46,
                    Role = UserRole.Student,
                    PermissionId = 4,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 47,
                    Role = UserRole.Student,
                    PermissionId = 5,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 48,
                    Role = UserRole.Student,
                    PermissionId = 6,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                new RolePermission
                {
                    RolePermissionId = 49,
                    Role = UserRole.Student,
                    PermissionId = 7,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = false
                },

                // =====================================================
                // SUPER ADMIN - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 57,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                // =====================================================
                // SUPER ADMIN - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 58,
                    Role = UserRole.SuperAdmin,
                    PermissionId = 9,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = true,
                    CanAccess = true
                },

                // =====================================================
                // HR - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 59,
                    Role = UserRole.HR,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // HR - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 60,
                    Role = UserRole.HR,
                    PermissionId = 9,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // OPERATION ASSOCIATE - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 61,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // OPERATION ASSOCIATE - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 62,
                    Role = UserRole.OperationAssociate,
                    PermissionId = 9,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // MENTOR - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 63,
                    Role = UserRole.Mentor,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // MENTOR - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 64,
                    Role = UserRole.Mentor,
                    PermissionId = 9,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // EMPLOYEE - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 65,
                    Role = UserRole.Employee,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // EMPLOYEE - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 66,
                    Role = UserRole.Employee,
                    PermissionId = 9,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // ORGANIZATION - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 67,
                    Role = UserRole.Organization,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // ORGANIZATION - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 68,
                    Role = UserRole.Organization,
                    PermissionId = 9,
                    CanView = true,
                    CanAdd = true,
                    CanEdit = true,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // STUDENT - LIVE CLASS
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 69,
                    Role = UserRole.Student,
                    PermissionId = 8,
                    CanView = true,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = true
                },

                // =====================================================
                // STUDENT - EMPLOYEE PROFILE
                // =====================================================
                new RolePermission
                {
                    RolePermissionId = 70,
                    Role = UserRole.Student,
                    PermissionId = 9,
                    CanView = false,
                    CanAdd = false,
                    CanEdit = false,
                    CanDelete = false,
                    CanAccess = false
                },
                
// =====================================================
// STUDENTS PERMISSIONS
// =====================================================

// SUPER ADMIN - STUDENTS
new RolePermission
{
    RolePermissionId = 107,
    Role = UserRole.SuperAdmin,
    PermissionId = 10,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = true,
    CanAccess = true
},

// ORGANIZATION - STUDENTS
new RolePermission
{
    RolePermissionId = 108,
    Role = UserRole.Organization,
    PermissionId = 10,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = true,
    CanAccess = true
},

// HR - STUDENTS
new RolePermission
{
    RolePermissionId = 109,
    Role = UserRole.HR,
    PermissionId = 10,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = true,
    CanAccess = true
},

// HR RECRUITER - STUDENTS
new RolePermission
{
    RolePermissionId = 110,
    Role = UserRole.HRRecruiter,
    PermissionId = 10,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

// HR EXECUTIVE - STUDENTS
new RolePermission
{
    RolePermissionId = 111,
    Role = UserRole.HRExecutive,
    PermissionId = 10,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

// OPERATION ASSOCIATE - STUDENTS
new RolePermission
{
    RolePermissionId = 112,
    Role = UserRole.OperationAssociate,
    PermissionId = 10,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

// MENTOR - STUDENTS
new RolePermission
{
    RolePermissionId = 113,
    Role = UserRole.Mentor,
    PermissionId = 10,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

// EMPLOYEE - STUDENTS
new RolePermission
{
    RolePermissionId = 114,
    Role = UserRole.Employee,
    PermissionId = 10,
    CanView = false,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = false
},

// STUDENT - STUDENTS
// A student should not manage the Students module
new RolePermission
{
    RolePermissionId = 115,
    Role = UserRole.Student,
    PermissionId = 10,
    CanView = false,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = false
},
// =====================================================
// HR - PERFORMANCE
// =====================================================

new RolePermission
{
    RolePermissionId = 116,
    Role = UserRole.HR,
    PermissionId = 12,
    CanView = true,
    CanAdd = false,
    CanEdit = false,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 117,
    Role = UserRole.HR,
    PermissionId = 13,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = true,
    CanAccess = true
},
// =====================================================
// HR - ANNOUNCEMENTS
// =====================================================

new RolePermission
{
    RolePermissionId = 118,
    Role = UserRole.HR,
    PermissionId = 14,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = true,
    CanAccess = true
},
new RolePermission
{
    RolePermissionId = 119,
    Role = UserRole.HR,
    PermissionId = 15,
    CanView = true,
    CanAdd = false,
    CanEdit = true,
    CanDelete = false,
    CanAccess = true
},

new RolePermission
{
    RolePermissionId = 121,
    Role = UserRole.HR,
    PermissionId = 17,
    CanView = true,
    CanAdd = true,
    CanEdit = true,
    CanDelete = true,
    CanAccess = true
}



            );


            // ==========================================
            // PUBLIC ENROLLMENT + UPI PAYMENT WORKFLOW
            // Maps to the existing CourseEnrollments / CoursePayments /
            // EnrollmentApprovalHistory / BatchAssignmentHistory /
            // OrganizationPaymentSettings tables (column names as in MySQL).
            // ==========================================

            modelBuilder.Entity<CourseEnrollment>(entity =>
            {
                entity.ToTable("CourseEnrollments");
                entity.HasKey(e => e.CourseEnrollmentId);

                entity.Property(e => e.CourseEnrollmentId).HasColumnName("Id");
                entity.Property(e => e.EnrollmentNumber).IsRequired().HasMaxLength(50);
                entity.Property(e => e.PaymentReference).IsRequired().HasMaxLength(100).HasDefaultValue("");
                entity.Property(e => e.BatchId).HasColumnName("CurrentBatchId");
                entity.Property(e => e.FeeAmount).HasColumnName("CourseFee").HasColumnType("decimal(18,2)");
                entity.Property(e => e.FullName).IsRequired().HasMaxLength(200);
                entity.Property(e => e.Email).IsRequired().HasMaxLength(254);
                entity.Property(e => e.Phone).HasColumnName("MobileNumber").IsRequired().HasMaxLength(20);
                entity.Property(e => e.HighestQualification).HasColumnName("Qualification").HasMaxLength(150);
                entity.Property(e => e.InstitutionName).HasColumnName("CollegeName").HasMaxLength(200);
                entity.Property(e => e.Address).HasMaxLength(500);
                entity.Property(e => e.EnrollmentStatus).HasConversion<string>().HasMaxLength(30);
                entity.Property(e => e.AccessTokenHash).HasColumnName("EnrollmentAccessKeyHash").HasMaxLength(64);
                entity.Property(e => e.AccessTokenExpiresAt).HasColumnName("EnrollmentAccessKeyExpiresAt");

                // Columns added for the UPI workflow.
                entity.Property(e => e.PaymentStatus).HasConversion<string>().HasMaxLength(30).HasDefaultValue(EnrollmentPaymentStatus.NotSubmitted).HasSentinel(EnrollmentPaymentStatus.NotSubmitted);
                entity.Property(e => e.AccountStatus).HasConversion<string>().HasMaxLength(30).HasDefaultValue(EnrollmentAccountStatus.NotCreated).HasSentinel(EnrollmentAccountStatus.NotCreated);
                entity.Property(e => e.ReviewedBy).HasMaxLength(100);
                entity.Property(e => e.RejectionReason).HasMaxLength(500);
                entity.Property(e => e.ConcurrencyStamp).HasMaxLength(64).IsConcurrencyToken();
                entity.Property(e => e.IdempotencyKeyHash).HasMaxLength(64);
                entity.HasIndex(e => e.IdempotencyKeyHash).IsUnique();

                entity.HasIndex(e => e.EnrollmentNumber).IsUnique();
                entity.HasIndex(e => e.PaymentReference).IsUnique();
                entity.HasIndex(e => e.CourseId);
                entity.HasIndex(e => e.BatchId);
                entity.HasIndex(e => new { e.OrganizationId, e.EnrollmentStatus });
                entity.HasIndex(e => new { e.StudentId, e.EnrollmentStatus });
                entity.HasIndex(e => new { e.OrganizationId, e.CourseId, e.Email });
                entity.HasIndex(e => e.UserId);

                entity.HasOne(e => e.Organization).WithMany()
                    .HasForeignKey(e => e.OrganizationId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Course).WithMany()
                    .HasForeignKey(e => e.CourseId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Batch).WithMany()
                    .HasForeignKey(e => e.BatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Student).WithMany()
                    .HasForeignKey(e => e.StudentId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.User).WithMany()
                    .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<CoursePayment>(entity =>
            {
                entity.ToTable("CoursePayments");
                entity.HasKey(p => p.CoursePaymentId);

                entity.Property(p => p.CoursePaymentId).HasColumnName("Id");
                entity.Property(p => p.CourseEnrollmentId).HasColumnName("EnrollmentId");
                entity.Property(p => p.UtrNumber).HasColumnName("UTRNumber").IsRequired().HasMaxLength(100);
                entity.Property(p => p.Amount).HasColumnType("decimal(18,2)");
                entity.Property(p => p.ScreenshotStoragePath).HasColumnName("ScreenshotPath").IsRequired().HasMaxLength(500);
                entity.Property(p => p.Status).HasColumnName("PaymentStatus").HasConversion<string>().HasMaxLength(30);
                entity.Property(p => p.RejectionReason).HasMaxLength(500);
                entity.Property(p => p.VerifiedByUserId).HasColumnName("VerifiedBy");
                entity.Property(p => p.ReviewedAt).HasColumnName("VerifiedAt");
                entity.Property(p => p.SubmittedAt).HasColumnName("CreatedAt");
                entity.Property(p => p.PaymentMethod).IsRequired().HasMaxLength(30).HasDefaultValue("");

                // Columns added for the UPI workflow.
                entity.Property(p => p.ScreenshotContentType).HasMaxLength(100);
                entity.Property(p => p.ScreenshotSha256).HasMaxLength(64);
                entity.Property(p => p.ReviewNote).HasColumnName("Remarks").HasMaxLength(500);
                entity.Property(p => p.ReviewedBy).HasMaxLength(100);
                entity.Property(p => p.IdempotencyKeyHash).HasMaxLength(64);
                entity.HasIndex(p => p.IdempotencyKeyHash).IsUnique();

                // A UTR can be used once, ever (also after a rejection).
                entity.HasIndex(p => p.UtrNumber).IsUnique();
                entity.HasIndex(p => new { p.CourseEnrollmentId, p.Status });
                entity.HasIndex(p => p.VerifiedByUserId);
                entity.HasIndex(p => p.ScreenshotSha256);

                entity.HasOne(p => p.CourseEnrollment).WithMany(e => e.Payments)
                    .HasForeignKey(p => p.CourseEnrollmentId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<User>().WithMany()
                    .HasForeignKey(p => p.VerifiedByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<EnrollmentApprovalHistory>(entity =>
            {
                entity.ToTable("EnrollmentApprovalHistory");
                entity.HasKey(h => h.EnrollmentApprovalHistoryId);

                entity.Property(h => h.EnrollmentApprovalHistoryId).HasColumnName("Id");
                entity.Property(h => h.CourseEnrollmentId).HasColumnName("EnrollmentId");
                entity.Property(h => h.Action).IsRequired().HasMaxLength(30);
                entity.Property(h => h.ActionByUserId).HasColumnName("ActionBy");
                entity.Property(h => h.Reason).HasColumnName("Remarks").HasMaxLength(500);
                entity.Property(h => h.Actor).HasMaxLength(100);
                entity.Property(h => h.FromStatus).HasMaxLength(100);
                entity.Property(h => h.ToStatus).HasMaxLength(100);

                entity.HasIndex(h => h.ActionByUserId);
                entity.HasIndex(h => new { h.CourseEnrollmentId, h.CreatedAt });

                entity.HasOne(h => h.CourseEnrollment).WithMany(e => e.StatusHistory)
                    .HasForeignKey(h => h.CourseEnrollmentId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<User>().WithMany()
                    .HasForeignKey(h => h.ActionByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<BatchAssignmentHistory>(entity =>
            {
                entity.ToTable("BatchAssignmentHistory");

                entity.Property(h => h.ActionByUserId).HasColumnName("ActionBy");
                entity.Property(h => h.Remarks).HasMaxLength(500);
                entity.Property(h => h.Actor).HasMaxLength(100);

                entity.HasIndex(h => h.ActionByUserId);
                entity.HasIndex(h => new { h.CourseEnrollmentId, h.CreatedAt });
                entity.HasIndex(h => h.NewBatchId);
                entity.HasIndex(h => h.PreviousBatchId);

                entity.HasOne(h => h.CourseEnrollment).WithMany()
                    .HasForeignKey(h => h.CourseEnrollmentId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Batch>().WithMany()
                    .HasForeignKey(h => h.NewBatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Batch>().WithMany()
                    .HasForeignKey(h => h.PreviousBatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<User>().WithMany()
                    .HasForeignKey(h => h.ActionByUserId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OrganizationPaymentSetting>(entity =>
            {
                entity.ToTable("OrganizationPaymentSettings");

                entity.Property(s => s.UpiId).IsRequired().HasMaxLength(150);
                entity.Property(s => s.PayeeName).IsRequired().HasMaxLength(200);
                entity.Property(s => s.QrCodePath).HasMaxLength(500);

                entity.HasIndex(s => s.OrganizationId).IsUnique();

                entity.HasOne(s => s.Organization).WithOne(o => o.PaymentSetting)
                    .HasForeignKey<OrganizationPaymentSetting>(s => s.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Portal branding: one row per organization, removed with it.
            modelBuilder.Entity<OrganizationBranding>(entity =>
            {
                entity.ToTable("OrganizationBrandings");
                entity.Property(b => b.PrimaryColor).IsRequired().HasMaxLength(7);
                entity.Property(b => b.SecondaryColor).IsRequired().HasMaxLength(7);
                entity.Property(b => b.AccentColor).HasMaxLength(7);
                entity.Property(b => b.BackgroundColor).HasMaxLength(7);
                entity.Property(b => b.Tagline).HasMaxLength(120);
                entity.Property(b => b.ApplyToPortals).HasDefaultValue(true);
                entity.HasIndex(b => b.OrganizationId).IsUnique();
                entity.HasOne(b => b.Organization).WithMany()
                    .HasForeignKey(b => b.OrganizationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // AI Career Intelligence (Phase 1): one career profile per student, goals owned by the profile.
            modelBuilder.Entity<CareerProfile>(entity =>
            {
                entity.ToTable("CareerProfiles");
                entity.Property(p => p.Education).HasMaxLength(100);
                entity.Property(p => p.Qualification).HasMaxLength(150);
                entity.Property(p => p.College).HasMaxLength(200);
                entity.Property(p => p.CurrentRole).HasMaxLength(120);
                entity.Property(p => p.ExperienceYears).HasPrecision(4, 1);
                entity.Property(p => p.WorkMode).HasMaxLength(20);
                entity.Property(p => p.ExpectedSalaryMin).HasPrecision(12, 2);
                entity.Property(p => p.ExpectedSalaryMax).HasPrecision(12, 2);
                entity.Property(p => p.SalaryCurrency).IsRequired().HasMaxLength(3).HasDefaultValue("INR");
                foreach (var json in new[] { nameof(CareerProfile.TechnicalSkillsJson), nameof(CareerProfile.ProgrammingLanguagesJson),
                    nameof(CareerProfile.FrameworksJson), nameof(CareerProfile.ToolsJson), nameof(CareerProfile.ProjectsJson),
                    nameof(CareerProfile.CertificationsJson), nameof(CareerProfile.PreferredTechnologiesJson),
                    nameof(CareerProfile.PreferredLocationsJson), nameof(CareerProfile.CareerInterestsJson) })
                    entity.Property<string>(json).IsRequired().HasColumnType("longtext");
                entity.HasIndex(p => p.StudentId).IsUnique();
                entity.HasIndex(p => p.OrganizationId);
                entity.HasOne(p => p.Student).WithMany()
                    .HasForeignKey(p => p.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(p => p.Organization).WithMany()
                    .HasForeignKey(p => p.OrganizationId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CareerGoal>(entity =>
            {
                entity.ToTable("CareerGoals");
                entity.Property(g => g.TargetRole).IsRequired().HasMaxLength(120);
                entity.Property(g => g.Timeframe).HasMaxLength(20);
                entity.Property(g => g.Notes).HasMaxLength(500);
                entity.HasIndex(g => new { g.CareerProfileId, g.SortOrder });
                entity.HasOne(g => g.CareerProfile).WithMany(p => p.Goals)
                    .HasForeignKey(g => g.CareerProfileId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // AI Interview Coach (Phase 2). Unique indexes stop duplicate answers, evaluations and reports.
            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewQuestionBank>(entity =>
            {
                entity.ToTable("InterviewQuestionBank");
                entity.Property(q => q.Mode).IsRequired().HasMaxLength(20);
                entity.Property(q => q.Technology).IsRequired().HasMaxLength(60);
                entity.Property(q => q.Category).IsRequired().HasMaxLength(60);
                entity.Property(q => q.Difficulty).IsRequired().HasMaxLength(20);
                entity.Property(q => q.QuestionText).IsRequired().HasMaxLength(2000);
                entity.Property(q => q.JobRolesJson).IsRequired().HasColumnType("longtext");
                entity.Property(q => q.ExpectedConceptsJson).IsRequired().HasColumnType("longtext");
                entity.Property(q => q.RubricJson).IsRequired().HasColumnType("longtext");
                entity.Property(q => q.ReferenceExplanation).HasColumnType("longtext");
                entity.Property(q => q.FollowUpGuidance).HasMaxLength(2000);
                entity.HasIndex(q => new { q.Mode, q.Difficulty, q.IsActive });
                entity.HasOne(q => q.Organization).WithMany().HasForeignKey(q => q.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewSession>(entity =>
            {
                entity.ToTable("InterviewSessions");
                entity.Property(s => s.Mode).IsRequired().HasMaxLength(20);
                entity.Property(s => s.JobRole).IsRequired().HasMaxLength(100);
                entity.Property(s => s.Difficulty).IsRequired().HasMaxLength(20);
                entity.Property(s => s.Status).IsRequired().HasMaxLength(20);
                entity.Property(s => s.TechnologiesJson).IsRequired().HasColumnType("longtext");
                entity.Property(s => s.PlannedQuestionIdsJson).IsRequired().HasColumnType("longtext");
                entity.Property(s => s.ConcurrencyStamp).IsRequired().HasMaxLength(32).IsConcurrencyToken();
                entity.HasIndex(s => new { s.OrganizationId, s.StudentId, s.StartedAt });
                entity.HasIndex(s => new { s.StudentId, s.Status });
                entity.HasOne(s => s.Student).WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(s => s.Organization).WithMany().HasForeignKey(s => s.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewQuestion>(entity =>
            {
                entity.ToTable("InterviewQuestions");
                entity.Property(q => q.QuestionText).IsRequired().HasMaxLength(2000);
                entity.Property(q => q.Category).IsRequired().HasMaxLength(60);
                entity.Property(q => q.Technology).IsRequired().HasMaxLength(60);
                entity.Property(q => q.Difficulty).IsRequired().HasMaxLength(20);
                entity.Property(q => q.ExpectedConceptsJson).IsRequired().HasColumnType("longtext");
                entity.Property(q => q.RubricJson).IsRequired().HasColumnType("longtext");
                entity.Property(q => q.ReferenceExplanation).HasColumnType("longtext");
                entity.HasIndex(q => new { q.InterviewSessionId, q.Sequence }).IsUnique();
                entity.HasOne(q => q.Session).WithMany(s => s.Questions).HasForeignKey(q => q.InterviewSessionId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(q => q.BankQuestion).WithMany().HasForeignKey(q => q.BankQuestionId).OnDelete(DeleteBehavior.SetNull);
                entity.HasOne(q => q.ParentQuestion).WithMany().HasForeignKey(q => q.ParentQuestionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewAnswer>(entity =>
            {
                entity.ToTable("InterviewAnswers");
                entity.Property(a => a.AnswerText).HasColumnType("longtext");
                entity.HasIndex(a => a.InterviewQuestionId).IsUnique();
                entity.HasOne(a => a.Question).WithOne(q => q.Answer)
                    .HasForeignKey<TalentSphereAPI.Models.Interview.InterviewAnswer>(a => a.InterviewQuestionId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewEvaluation>(entity =>
            {
                entity.ToTable("InterviewEvaluations");
                entity.Property(e => e.Status).IsRequired().HasMaxLength(20);
                entity.Property(e => e.RubricScore).HasPrecision(5, 2);
                entity.Property(e => e.AiScore).HasPrecision(5, 2);
                entity.Property(e => e.FinalScore).HasPrecision(5, 2);
                entity.Property(e => e.CriteriaJson).IsRequired().HasColumnType("longtext");
                entity.Property(e => e.MatchedConceptsJson).IsRequired().HasColumnType("longtext");
                entity.Property(e => e.MissingConceptsJson).IsRequired().HasColumnType("longtext");
                entity.Property(e => e.Feedback).HasColumnType("longtext");
                entity.Property(e => e.ScoringVersion).IsRequired().HasMaxLength(40);
                entity.Property(e => e.AiProvider).HasMaxLength(60);
                entity.Property(e => e.AiModel).HasMaxLength(120);
                entity.Property(e => e.AiPromptVersion).HasMaxLength(40);
                entity.HasIndex(e => e.InterviewAnswerId).IsUnique();
                entity.HasOne(e => e.Answer).WithOne(a => a.Evaluation)
                    .HasForeignKey<TalentSphereAPI.Models.Interview.InterviewEvaluation>(e => e.InterviewAnswerId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewReport>(entity =>
            {
                entity.ToTable("InterviewReports");
                entity.Property(r => r.OverallScore).HasPrecision(5, 2);
                entity.Property(r => r.RubricAverage).HasPrecision(5, 2);
                entity.Property(r => r.AiAverage).HasPrecision(5, 2);
                entity.Property(r => r.CompletionStatus).IsRequired().HasMaxLength(20);
                entity.Property(r => r.ScoringVersion).IsRequired().HasMaxLength(40);
                foreach (var json in new[] { "AreaScoresJson", "StrongAreasJson", "WeakAreasJson", "MissingConceptsJson", "RecommendedTopicsJson" })
                    entity.Property<string>(json).IsRequired().HasColumnType("longtext");
                entity.HasIndex(r => r.InterviewSessionId).IsUnique();
                entity.HasOne(r => r.Session).WithOne(s => s.Report)
                    .HasForeignKey<TalentSphereAPI.Models.Interview.InterviewReport>(r => r.InterviewSessionId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Interview.InterviewMentorReview>(entity =>
            {
                entity.ToTable("InterviewMentorReviews");
                entity.Property(r => r.Comment).HasMaxLength(4000);
                entity.Property(r => r.RecommendedMode).HasMaxLength(20);
                entity.Property(r => r.RecommendedDifficulty).HasMaxLength(20);
                entity.Property(r => r.RecommendedTopic).HasMaxLength(120);
                entity.HasIndex(r => new { r.InterviewSessionId, r.MentorId }).IsUnique();
                entity.HasOne(r => r.Session).WithMany(s => s.MentorReviews).HasForeignKey(r => r.InterviewSessionId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(r => r.Mentor).WithMany().HasForeignKey(r => r.MentorId).OnDelete(DeleteBehavior.Restrict);
            });

            // Kini AI Copilot: conversations are isolated by organization, role and caller (UserKey).
            modelBuilder.Entity<TalentSphereAPI.Models.Assistant.AssistantConversation>(entity =>
            {
                entity.ToTable("AssistantConversations");
                entity.Property(c => c.Role).IsRequired().HasMaxLength(30);
                entity.Property(c => c.UserKey).IsRequired().HasMaxLength(60);
                entity.Property(c => c.Title).IsRequired().HasMaxLength(120);
                entity.HasIndex(c => new { c.OrganizationId, c.Role, c.UserKey, c.UpdatedAt });
                entity.HasOne(c => c.Organization).WithMany().HasForeignKey(c => c.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.Assistant.AssistantMessage>(entity =>
            {
                entity.ToTable("AssistantMessages");
                entity.Property(m => m.Sender).IsRequired().HasMaxLength(10);
                entity.Property(m => m.Content).IsRequired().HasColumnType("longtext");
                entity.Property(m => m.BlocksJson).HasColumnType("longtext");
                entity.Property(m => m.ToolCallsJson).HasColumnType("longtext");
                entity.Property(m => m.PageType).HasMaxLength(40);
                entity.Property(m => m.Model).HasMaxLength(100);
                entity.Property(m => m.FailureCode).HasMaxLength(40);
                entity.Property(m => m.CostUsd).HasPrecision(12, 6);
                entity.HasIndex(m => new { m.AssistantConversationId, m.CreatedAt });
                entity.HasIndex(m => m.CreatedAt);
                entity.HasOne(m => m.Conversation).WithMany(c => c.Messages).HasForeignKey(m => m.AssistantConversationId).OnDelete(DeleteBehavior.Cascade);
            });

            // Institute public AI admission assistant: every row carries the institute it belongs to.
            modelBuilder.Entity<TalentSphereAPI.Models.PublicAssistant.PublicAssistantSettings>(entity =>
            {
                entity.ToTable("PublicAssistantSettings");
                entity.Property(x => x.AssistantName).HasMaxLength(60);
                entity.Property(x => x.Subtitle).HasMaxLength(80);
                entity.Property(x => x.WelcomeMessage).HasMaxLength(400);
                entity.Property(x => x.Placeholder).HasMaxLength(80);
                entity.Property(x => x.PrimaryColor).HasMaxLength(7);
                entity.Property(x => x.AccentColor).HasMaxLength(7);
                entity.Property(x => x.SuggestedQuestionsJson).HasMaxLength(1000);
                entity.Property(x => x.AdmissionInfo).HasMaxLength(3000);
                entity.Property(x => x.UpdatedBy).HasMaxLength(60);
                entity.HasIndex(x => x.OrganizationId).IsUnique();
                entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.PublicAssistant.PublicAssistantFaq>(entity =>
            {
                entity.ToTable("PublicAssistantFaqs");
                entity.Property(x => x.Question).IsRequired().HasMaxLength(200);
                entity.Property(x => x.Answer).IsRequired().HasMaxLength(1500);
                entity.HasIndex(x => new { x.OrganizationId, x.SortOrder });
                entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.PublicAssistant.PublicAssistantSession>(entity =>
            {
                entity.ToTable("PublicAssistantSessions");
                entity.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);
                entity.Property(x => x.VisitorHash).IsRequired().HasMaxLength(64);
                entity.HasIndex(x => x.TokenHash).IsUnique();
                entity.HasIndex(x => new { x.OrganizationId, x.LastActiveAt });
                entity.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<GetInTouch>().WithMany().HasForeignKey(x => x.EnquiryId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.PublicAssistant.PublicAssistantMessage>(entity =>
            {
                entity.ToTable("PublicAssistantMessages");
                entity.Property(x => x.Sender).IsRequired().HasMaxLength(10);
                entity.Property(x => x.Content).IsRequired().HasColumnType("longtext");
                entity.Property(x => x.CardsJson).HasColumnType("longtext");
                entity.Property(x => x.Intent).HasMaxLength(40);
                entity.Property(x => x.Model).HasMaxLength(100);
                entity.Property(x => x.FailureCode).HasMaxLength(40);
                entity.Property(x => x.CostUsd).HasPrecision(12, 6);
                entity.HasIndex(x => new { x.SessionId, x.CreatedAt });
                entity.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
                entity.HasOne(x => x.Session).WithMany(s => s.Messages).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            });

            // Module-based course progress (syllabus versions, module mentors, class reports, student progress).
            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.CourseSyllabusVersion>(entity =>
            {
                entity.ToTable("CourseSyllabusVersions");
                entity.HasIndex(v => new { v.CourseId, v.VersionNumber }).IsUnique();
                entity.HasIndex(v => new { v.OrganizationId, v.Status });
                entity.HasOne<Course>().WithMany().HasForeignKey(v => v.CourseId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Organization>().WithMany().HasForeignKey(v => v.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.CourseSyllabusVersionModule>(entity =>
            {
                entity.ToTable("CourseSyllabusVersionModules");
                entity.HasIndex(m => new { m.SyllabusVersionId, m.ModuleId }).IsUnique();
                entity.HasOne(m => m.SyllabusVersion).WithMany(v => v.Modules).HasForeignKey(m => m.SyllabusVersionId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<CourseModule>().WithMany().HasForeignKey(m => m.ModuleId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Batch>()
                .HasOne<TalentSphereAPI.Models.ModuleProgress.CourseSyllabusVersion>()
                .WithMany()
                .HasForeignKey(b => b.SyllabusVersionId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<BatchModuleCompletion>(entity =>
            {
                entity.Property(x => x.ConcurrencyVersion).IsConcurrencyToken();
                entity.Property(x => x.Status).HasMaxLength(20);
            });

            modelBuilder.Entity<LiveClass>(entity =>
            {
                entity.Property(x => x.ClassType).HasMaxLength(20);
                entity.HasOne<CourseTopic>().WithMany().HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.BatchModuleAssignment>(entity =>
            {
                entity.ToTable("BatchModuleAssignments");
                entity.HasIndex(a => new { a.BatchId, a.ModuleId }).IsUnique();
                entity.HasIndex(a => a.MentorId);
                entity.HasOne<Batch>().WithMany().HasForeignKey(a => a.BatchId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<CourseModule>().WithMany().HasForeignKey(a => a.ModuleId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Mentor>().WithMany().HasForeignKey(a => a.MentorId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.ClassCompletionReport>(entity =>
            {
                entity.ToTable("ClassCompletionReports");
                entity.HasIndex(r => r.LiveClassId).IsUnique();
                entity.HasIndex(r => new { r.BatchId, r.ModuleId });
                entity.HasIndex(r => new { r.OrganizationId, r.SubmittedAtUtc });
                entity.HasOne<LiveClass>().WithMany().HasForeignKey(r => r.LiveClassId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Batch>().WithMany().HasForeignKey(r => r.BatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<CourseModule>().WithMany().HasForeignKey(r => r.ModuleId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Mentor>().WithMany().HasForeignKey(r => r.MentorId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.ClassCompletionReportTopic>(entity =>
            {
                entity.ToTable("ClassCompletionReportTopics");
                entity.HasIndex(t => new { t.ClassCompletionReportId, t.TopicId }).IsUnique();
                entity.HasOne(t => t.Report).WithMany(r => r.Topics).HasForeignKey(t => t.ClassCompletionReportId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<CourseTopic>().WithMany().HasForeignKey(t => t.TopicId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.StudentModuleProgress>(entity =>
            {
                entity.ToTable("StudentModuleProgress");
                entity.HasIndex(p => new { p.StudentId, p.BatchId, p.ModuleId }).IsUnique();
                entity.HasIndex(p => new { p.OrganizationId, p.BatchId });
                entity.HasOne<Student>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Batch>().WithMany().HasForeignKey(p => p.BatchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<CourseModule>().WithMany().HasForeignKey(p => p.ModuleId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.ModuleProgress.ModuleProgressAuditLog>(entity =>
            {
                entity.ToTable("ModuleProgressAuditLogs");
                entity.HasIndex(a => new { a.OrganizationId, a.AtUtc });
                entity.HasIndex(a => new { a.EntityType, a.EntityId });
            });

            // Course planning: mentor availability (organization-owned, one mentor per row).
            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.MentorAvailabilitySlot>(entity =>
            {
                entity.ToTable("MentorAvailabilitySlots");
                entity.HasIndex(a => new { a.OrganizationId, a.MentorId, a.DayOfWeek });
                entity.HasOne<Mentor>().WithMany().HasForeignKey(a => a.MentorId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.MentorAvailabilityException>(entity =>
            {
                entity.ToTable("MentorAvailabilityExceptions");
                entity.HasIndex(a => new { a.OrganizationId, a.MentorId, a.StartDate });
                entity.HasOne<Mentor>().WithMany().HasForeignKey(a => a.MentorId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.LiveClassScheduleChange>(entity =>
            {
                entity.ToTable("LiveClassScheduleChanges");
                entity.HasIndex(c => c.LiveClassId);
                entity.HasIndex(c => new { c.OrganizationId, c.ChangedAtUtc });
                entity.HasOne<LiveClass>().WithMany().HasForeignKey(c => c.LiveClassId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<LiveClass>().Property(c => c.DeliveryMode).HasDefaultValue("Online");

            // Class check-in/out: one session per class, at most one active session per mentor.
            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.ClassSession>(entity =>
            {
                entity.ToTable("ClassSessions");
                entity.HasIndex(s => s.LiveClassId).IsUnique();
                entity.HasIndex(s => s.ActiveMentorId).IsUnique();
                entity.HasIndex(s => new { s.OrganizationId, s.MentorId, s.StartedAtUtc });
                entity.HasOne<LiveClass>().WithMany().HasForeignKey(s => s.LiveClassId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Mentor>().WithMany().HasForeignKey(s => s.MentorId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.ClassSessionCorrection>(entity =>
            {
                entity.ToTable("ClassSessionCorrections");
                entity.HasIndex(c => new { c.OrganizationId, c.Status });
                entity.HasIndex(c => new { c.MentorId, c.RequestedAtUtc });
                entity.HasOne<LiveClass>().WithMany().HasForeignKey(c => c.LiveClassId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne<Mentor>().WithMany().HasForeignKey(c => c.MentorId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.MentorWorkLog>(entity =>
            {
                entity.ToTable("MentorWorkLogs");
                entity.HasIndex(w => new { w.OrganizationId, w.Status });
                entity.HasIndex(w => new { w.MentorId, w.WorkDate });
                entity.HasOne<Mentor>().WithMany().HasForeignKey(w => w.MentorId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<TalentSphereAPI.Models.CoursePlanning.TeachingPolicy>(entity =>
            {
                entity.ToTable("TeachingPolicies");
                entity.Property(p => p.OrganizationId).ValueGeneratedNever();
            });

            modelBuilder.Entity<LeaveRequestAttachment>(entity =>
            {
                entity.ToTable("LeaveRequestAttachments");
                entity.HasKey(a => a.LeaveRequestAttachmentId);

                entity.Property(a => a.OriginalFileName).IsRequired().HasMaxLength(255);
                entity.Property(a => a.ContentType).IsRequired().HasMaxLength(100);
                entity.Property(a => a.Sha256).IsRequired().HasMaxLength(64);
                entity.Property(a => a.StoragePath).IsRequired().HasMaxLength(500);

                entity.HasIndex(a => new { a.OrganizationId, a.LeaveRequestId });

                entity.HasOne(a => a.LeaveRequest)
                    .WithMany()
                    .HasForeignKey(a => a.LeaveRequestId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PasswordSetupToken>(entity =>
            {
                entity.ToTable("PasswordSetupTokens");

                entity.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);

                entity.HasIndex(t => t.TokenHash).IsUnique();
                entity.HasIndex(t => new { t.UserId, t.UsedAt });

                entity.Property(t => t.Purpose).HasConversion<string>().HasMaxLength(32);

                // Single use: a second concurrent completion fails its UPDATE.
                entity.Property(t => t.UsedAt).IsConcurrencyToken();

                entity.HasOne(t => t.User).WithMany()
                    .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(t => t.CourseEnrollment).WithMany()
                    .HasForeignKey(t => t.CourseEnrollmentId).OnDelete(DeleteBehavior.SetNull);
            });

        }

        // ==========================================
        // Super Admin Phase 4: platform billing
        // ==========================================
        private static void ConfigurePlatformBilling(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Organization>()
                .Property(o => o.SubscriptionPolicy).HasConversion<string>().HasMaxLength(20).IsRequired();

            modelBuilder.Entity<SubscriptionPlan>(e =>
            {
                e.ToTable("SubscriptionPlans");
                e.HasKey(x => x.PlanId);
                e.Property(x => x.Code).HasMaxLength(30).IsRequired();
                e.HasIndex(x => x.Code).IsUnique();
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(1000);
                e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
                e.Property(x => x.MonthlyPrice).HasPrecision(18, 2);
                e.Property(x => x.AnnualPrice).HasPrecision(18, 2);
                e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
                e.Property(x => x.FeaturesJson).HasMaxLength(4000);
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasIndex(x => x.Status);
            });

            modelBuilder.Entity<Subscription>(e =>
            {
                e.Property(x => x.BillingCycle).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
                e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
                e.Property(x => x.CancelReason).HasMaxLength(500);
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.ScheduledPlanId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => new { x.OrganizationId, x.Status });
                e.HasIndex(x => x.ExpiryDate);
            });

            modelBuilder.Entity<SubscriptionOrder>(e =>
            {
                e.ToTable("SubscriptionOrders");
                e.HasKey(x => x.OrderId);
                e.Property(x => x.OrderNumber).HasMaxLength(30).IsRequired();
                e.HasIndex(x => x.OrderNumber).IsUnique();
                e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.BillingCycle).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
                e.Property(x => x.PlanCode).HasMaxLength(30).IsRequired();
                e.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
                e.Property(x => x.BaseAmount).HasPrecision(18, 2);
                e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
                e.Property(x => x.TaxLabel).HasMaxLength(30);
                e.Property(x => x.TaxPercent).HasPrecision(5, 2);
                e.Property(x => x.TaxAmount).HasPrecision(18, 2);
                e.Property(x => x.TotalAmount).HasPrecision(18, 2);
                e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
                e.Property(x => x.AccessKeyHash).HasMaxLength(64);
                e.HasIndex(x => x.AccessKeyHash);
                e.Property(x => x.IdempotencyKeyHash).HasMaxLength(64);
                e.HasIndex(x => new { x.OrganizationId, x.IdempotencyKeyHash }).IsUnique();
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Subscription).WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
                e.HasIndex(x => new { x.OrganizationId, x.Status });
            });

            modelBuilder.Entity<SubscriptionPayment>(e =>
            {
                e.ToTable("SubscriptionPayments");
                e.HasKey(x => x.PaymentId);
                e.Property(x => x.Utr).HasMaxLength(30).IsRequired();
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.ProofPath).HasMaxLength(500).IsRequired();
                e.Property(x => x.ProofContentType).HasMaxLength(100).IsRequired();
                e.Property(x => x.ProofSha256).HasMaxLength(64).IsRequired();
                e.Property(x => x.Source).HasMaxLength(20).IsRequired().HasDefaultValue(SubscriptionPaymentSource.Manual);
                e.Property(x => x.GatewayPaymentId).HasMaxLength(64);
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
                e.Property(x => x.RejectionReason).HasMaxLength(500);
                e.Property(x => x.ActiveUtrKey).HasMaxLength(30);
                e.HasIndex(x => x.ActiveUtrKey).IsUnique();
                e.HasIndex(x => x.VerifiedOrderKey).IsUnique();
                e.HasIndex(x => x.Utr);
                e.HasIndex(x => new { x.Status, x.SubmittedAt });
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<SubscriptionInvoice>(e =>
            {
                e.ToTable("SubscriptionInvoices");
                e.HasKey(x => x.InvoiceId);
                e.Property(x => x.InvoiceNumber).HasMaxLength(40).IsRequired();
                e.HasIndex(x => x.InvoiceNumber).IsUnique();
                e.HasIndex(x => x.OrderId).IsUnique();
                e.Property(x => x.SellerName).HasMaxLength(200).IsRequired();
                e.Property(x => x.SellerAddress).HasMaxLength(500);
                e.Property(x => x.SellerGstNumber).HasMaxLength(20);
                e.Property(x => x.BuyerName).HasMaxLength(200).IsRequired();
                e.Property(x => x.BuyerCode).HasMaxLength(30);
                e.Property(x => x.BuyerAddress).HasMaxLength(700);
                e.Property(x => x.BuyerGstNumber).HasMaxLength(20);
                e.Property(x => x.BuyerEmail).HasMaxLength(256);
                e.Property(x => x.PlanName).HasMaxLength(100).IsRequired();
                e.Property(x => x.BillingCycle).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.BaseAmount).HasPrecision(18, 2);
                e.Property(x => x.DiscountAmount).HasPrecision(18, 2);
                e.Property(x => x.TaxLabel).HasMaxLength(30);
                e.Property(x => x.TaxPercent).HasPrecision(5, 2);
                e.Property(x => x.TaxAmount).HasPrecision(18, 2);
                e.Property(x => x.TotalAmount).HasPrecision(18, 2);
                e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
                e.Property(x => x.PaymentReference).HasMaxLength(30);
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.HasIndex(x => new { x.OrganizationId, x.IssuedAt });
                e.HasIndex(x => x.IssuedAt);
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<SubscriptionHistory>(e =>
            {
                e.ToTable("SubscriptionHistory");
                e.HasKey(x => x.Id);
                e.Property(x => x.Action).HasMaxLength(40).IsRequired();
                e.Property(x => x.FromStatus).HasMaxLength(30);
                e.Property(x => x.ToStatus).HasMaxLength(30);
                e.Property(x => x.ActorType).HasMaxLength(30).IsRequired();
                e.Property(x => x.Notes).HasMaxLength(1000);
                e.HasIndex(x => new { x.SubscriptionId, x.CreatedAt });
                e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
                e.HasOne(x => x.Subscription).WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<SubscriptionNotification>(e =>
            {
                e.ToTable("SubscriptionNotifications");
                e.HasKey(x => x.Id);
                e.Property(x => x.Kind).HasMaxLength(20).IsRequired();
                e.Property(x => x.Channel).HasMaxLength(20).IsRequired();
                e.HasIndex(x => new { x.SubscriptionId, x.Kind, x.PeriodEnd, x.Channel }).IsUnique();
                e.HasOne(x => x.Subscription).WithMany().HasForeignKey(x => x.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OrganizationYoupiMerchant>(e =>
            {
                e.ToTable("OrganizationYoupiMerchants");
                e.HasKey(x => x.Id);
                e.Property(x => x.MerchantId).HasMaxLength(64).IsRequired();
                e.Property(x => x.MerchantKeyProtected).HasMaxLength(500).IsRequired();
                e.Property(x => x.WebhookSecretProtected).HasMaxLength(500).IsRequired();
                e.Property(x => x.RouteKey).HasMaxLength(64).IsRequired();
                e.Property(x => x.VerifiedUpiId).HasMaxLength(100).IsRequired();
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(64).IsConcurrencyToken();
                e.HasIndex(x => x.OrganizationId).IsUnique();     // one merchant per institute
                e.HasIndex(x => x.MerchantId).IsUnique();         // a merchant serves one institute only
                e.HasIndex(x => x.RouteKey).IsUnique();
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            // Phase 6B: institute public websites.
            modelBuilder.Entity<Organization>().HasIndex(x => x.Slug).IsUnique();
            modelBuilder.Entity<OrganizationWebsite>(e =>
            {
                e.ToTable("OrganizationWebsites");
                e.HasKey(x => x.Id);
                e.Property(x => x.TemplateCode).HasMaxLength(60).IsRequired();
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.DraftJson).HasColumnType("longtext");
                e.Property(x => x.PublishedJson).HasColumnType("longtext");
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(64).IsConcurrencyToken();
                e.HasIndex(x => x.OrganizationId).IsUnique();     // one website per institute
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<OrganizationTestimonial>(e =>
            {
                e.ToTable("OrganizationTestimonials");
                e.HasKey(x => x.Id);
                e.Property(x => x.AuthorName).HasMaxLength(100).IsRequired();
                e.Property(x => x.AuthorDetail).HasMaxLength(100);
                e.Property(x => x.Quote).HasMaxLength(600).IsRequired();
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(64).IsConcurrencyToken();
                e.HasIndex(x => new { x.OrganizationId, x.IsPublished, x.SortOrder });
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<OrganizationSlugRedirect>(e =>
            {
                e.ToTable("OrganizationSlugRedirects");
                e.HasKey(x => x.Id);
                e.Property(x => x.OldSlug).HasMaxLength(30).IsRequired();
                e.HasIndex(x => x.OldSlug).IsUnique();             // an old address points to one institute
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlatformPaymentSetting>(e =>
            {
                e.ToTable("PlatformPaymentSettings");
                e.HasKey(x => x.Id);
                e.Property(x => x.Id).ValueGeneratedNever();
                e.Property(x => x.OwnerName).HasMaxLength(150).IsRequired();
                e.Property(x => x.BusinessName).HasMaxLength(200).IsRequired();
                e.Property(x => x.BusinessAddress).HasMaxLength(500);
                e.Property(x => x.GstNumber).HasMaxLength(20);
                e.Property(x => x.UpiId).HasMaxLength(150);
                e.Property(x => x.QrCodePath).HasMaxLength(500);
                e.Property(x => x.BankName).HasMaxLength(150);
                e.Property(x => x.AccountHolderName).HasMaxLength(150);
                e.Property(x => x.AccountNumberProtected).HasMaxLength(1000);
                e.Property(x => x.AccountNumberLast4).HasMaxLength(4);
                e.Property(x => x.Ifsc).HasMaxLength(11);
                e.Property(x => x.Instructions).HasMaxLength(2000);
                e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
                e.Property(x => x.InvoicePrefix).HasMaxLength(10).IsRequired();
                e.Property(x => x.TaxLabel).HasMaxLength(30);
                e.Property(x => x.TaxPercent).HasPrecision(5, 2);
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
            });
        }

        // ==========================================
        // Super Admin Phase 5: features, limits, platform roles
        // ==========================================
        private static void ConfigureFeatureAccess(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<SuperAdmin>(e =>
            {
                e.Property(x => x.FullName).HasMaxLength(150);
            });

            modelBuilder.Entity<Subscription>().Property(x => x.EntitledFeaturesJson).HasMaxLength(4000);

            modelBuilder.Entity<PlatformFeature>(e =>
            {
                e.ToTable("PlatformFeatures");
                e.HasKey(x => x.FeatureId);
                e.Property(x => x.Code).HasMaxLength(60).IsRequired();
                e.HasIndex(x => x.Code).IsUnique();
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Category).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.Description).HasMaxLength(500);
            });

            modelBuilder.Entity<PlanFeature>(e =>
            {
                e.ToTable("PlanFeatures");
                e.HasKey(x => x.PlanFeatureId);
                e.HasIndex(x => new { x.PlanId, x.FeatureId }).IsUnique();
                e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Feature).WithMany().HasForeignKey(x => x.FeatureId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OrganizationFeatureOverride>(e =>
            {
                e.ToTable("OrganizationFeatureOverrides");
                e.HasKey(x => x.OverrideId);
                e.HasIndex(x => new { x.OrganizationId, x.FeatureId }).IsUnique();
                e.Property(x => x.Mode).HasConversion<string>().HasMaxLength(10).IsRequired();
                e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Feature).WithMany().HasForeignKey(x => x.FeatureId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OrganizationUsageLimit>(e =>
            {
                e.ToTable("OrganizationUsageLimits");
                e.HasKey(x => x.OrganizationId);
                e.Property(x => x.OrganizationId).ValueGeneratedNever();
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasOne(x => x.Organization).WithOne().HasForeignKey<OrganizationUsageLimit>(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<FeatureChangeHistory>(e =>
            {
                e.ToTable("FeatureChangeHistory");
                e.HasKey(x => x.Id);
                e.Property(x => x.ChangeType).HasMaxLength(20).IsRequired();
                e.Property(x => x.FeatureCode).HasMaxLength(60);
                e.Property(x => x.PreviousValue).HasMaxLength(1000);
                e.Property(x => x.NewValue).HasMaxLength(1000);
                e.Property(x => x.Reason).HasMaxLength(500);
                e.HasIndex(x => x.CreatedAt);
                e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
                e.HasIndex(x => new { x.PlanId, x.CreatedAt });
            });

            modelBuilder.Entity<PlatformRole>(e =>
            {
                e.ToTable("PlatformRoles");
                e.HasKey(x => x.RoleId);
                e.Property(x => x.Code).HasMaxLength(40).IsRequired();
                e.HasIndex(x => x.Code).IsUnique();
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(500);
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
            });

            modelBuilder.Entity<PlatformPermission>(e =>
            {
                e.ToTable("PlatformPermissions");
                e.HasKey(x => x.PermissionId);
                e.Property(x => x.Code).HasMaxLength(60).IsRequired();
                e.HasIndex(x => x.Code).IsUnique();
                e.Property(x => x.Module).HasMaxLength(40).IsRequired();
                e.Property(x => x.Action).HasMaxLength(30).IsRequired();
                e.Property(x => x.Description).HasMaxLength(300);
            });

            modelBuilder.Entity<PlatformRolePermission>(e =>
            {
                e.ToTable("PlatformRolePermissions");
                e.HasKey(x => new { x.RoleId, x.PermissionId });
                e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Permission).WithMany().HasForeignKey(x => x.PermissionId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PlatformUserRole>(e =>
            {
                e.ToTable("PlatformUserRoles");
                e.HasKey(x => new { x.SuperAdminId, x.RoleId });
                e.HasOne(x => x.SuperAdmin).WithMany().HasForeignKey(x => x.SuperAdminId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Role).WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            });
        }

        // ================= Super Admin Phase 6: platform operations =================
        private static void ConfigurePlatformOperations(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Notification>(e =>
            {
                e.Property(x => x.DedupKey).HasMaxLength(150);
                e.HasIndex(x => x.DedupKey).IsUnique();
                e.Property(x => x.Link).HasMaxLength(300);
                e.HasOne(x => x.SuperAdmin).WithMany().HasForeignKey(x => x.SuperAdminId).OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(x => new { x.SuperAdminId, x.IsRead });
            });

            modelBuilder.Entity<PlatformSupportTicket>(e =>
            {
                e.ToTable("PlatformSupportTickets");
                e.HasKey(x => x.TicketId);
                e.Property(x => x.TicketNumber).HasMaxLength(20);
                e.HasIndex(x => x.TicketNumber).IsUnique();
                e.Property(x => x.CreatedByType).HasMaxLength(30).IsRequired();
                e.Property(x => x.CreatedByName).HasMaxLength(150);
                e.Property(x => x.ContactEmail).HasMaxLength(150).IsRequired();
                e.Property(x => x.Subject).HasMaxLength(200).IsRequired();
                e.Property(x => x.Description).HasMaxLength(8000).IsRequired();
                e.Property(x => x.Category).HasMaxLength(60).IsRequired();
                e.Property(x => x.RelatedModule).HasMaxLength(60);
                e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(10).IsRequired();
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasIndex(x => new { x.OrganizationId, x.Status });
                e.HasIndex(x => new { x.Status, x.Priority });
                e.HasIndex(x => new { x.AssignedToSuperAdminId, x.Status });
                e.HasIndex(x => x.CreatedAt);
                e.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToSuperAdminId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlatformSupportMessage>(e =>
            {
                e.ToTable("PlatformSupportMessages");
                e.HasKey(x => x.MessageId);
                e.Property(x => x.AuthorType).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.AuthorName).HasMaxLength(150);
                e.Property(x => x.Body).HasMaxLength(8000).IsRequired();
                e.HasIndex(x => new { x.TicketId, x.CreatedAt });
                e.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlatformSupportAttachment>(e =>
            {
                e.ToTable("PlatformSupportAttachments");
                e.HasKey(x => x.AttachmentId);
                e.Property(x => x.StoragePath).HasMaxLength(300).IsRequired();
                e.Property(x => x.OriginalFileName).HasMaxLength(200).IsRequired();
                e.Property(x => x.ContentType).HasMaxLength(60).IsRequired();
                e.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
                e.Property(x => x.UploadedByType).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.ScanStatus).HasMaxLength(20).IsRequired();
                e.HasIndex(x => x.TicketId);
                e.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Message).WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlatformSupportTicketHistory>(e =>
            {
                e.ToTable("PlatformSupportTicketHistory");
                e.HasKey(x => x.HistoryId);
                e.Property(x => x.Action).HasMaxLength(40).IsRequired();
                e.Property(x => x.FromValue).HasMaxLength(200);
                e.Property(x => x.ToValue).HasMaxLength(200);
                e.Property(x => x.ActorType).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.ActorName).HasMaxLength(150);
                e.Property(x => x.Note).HasMaxLength(500);
                e.HasIndex(x => new { x.TicketId, x.CreatedAt });
                e.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PlatformSupportSlaPolicy>(e =>
            {
                e.ToTable("PlatformSupportSlaPolicies");
                e.HasKey(x => x.Priority);
                e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(10);
            });

            modelBuilder.Entity<PlatformAnnouncement>(e =>
            {
                e.ToTable("PlatformAnnouncements");
                e.HasKey(x => x.AnnouncementId);
                e.Property(x => x.Title).HasMaxLength(200).IsRequired();
                e.Property(x => x.Body).HasMaxLength(5000).IsRequired();
                e.Property(x => x.Type).HasMaxLength(40).IsRequired();
                e.Property(x => x.Priority).HasMaxLength(20).IsRequired();
                e.Property(x => x.TargetScope).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.AudienceJson).HasMaxLength(500).IsRequired();
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
                e.Property(x => x.AttachmentPath).HasMaxLength(300);
                e.Property(x => x.AttachmentName).HasMaxLength(200);
                e.Property(x => x.AttachmentType).HasMaxLength(60);
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
                e.HasIndex(x => new { x.Status, x.PublishAt });
                e.HasIndex(x => x.ExpiresAt);
            });

            modelBuilder.Entity<PlatformAnnouncementTarget>(e =>
            {
                e.ToTable("PlatformAnnouncementTargets");
                e.HasKey(x => new { x.AnnouncementId, x.TargetType, x.TargetId });
                e.Property(x => x.TargetType).HasMaxLength(20);
                e.HasIndex(x => new { x.TargetType, x.TargetId });
                e.HasOne(x => x.Announcement).WithMany(a => a.Targets).HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PlatformAnnouncementRead>(e =>
            {
                e.ToTable("PlatformAnnouncementReads");
                e.HasKey(x => new { x.AnnouncementId, x.ReaderType, x.ReaderId });
                e.Property(x => x.ReaderType).HasMaxLength(30);
                e.HasOne(x => x.Announcement).WithMany().HasForeignKey(x => x.AnnouncementId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PlatformNotificationPreference>(e =>
            {
                e.ToTable("PlatformNotificationPreferences");
                e.HasKey(x => new { x.RecipientType, x.RecipientId, x.NotificationType });
                e.Property(x => x.RecipientType).HasMaxLength(30);
                e.Property(x => x.NotificationType).HasMaxLength(60);
            });

            modelBuilder.Entity<PlatformEmailOutbox>(e =>
            {
                e.ToTable("PlatformEmailOutbox");
                e.HasKey(x => x.Id);
                e.Property(x => x.ToEmail).HasMaxLength(150).IsRequired();
                e.Property(x => x.Subject).HasMaxLength(250).IsRequired();
                e.Property(x => x.HtmlBody).HasColumnType("mediumtext").IsRequired();
                e.Property(x => x.DedupKey).HasMaxLength(150).IsRequired();
                e.HasIndex(x => x.DedupKey).IsUnique();
                e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10).IsRequired();
                e.Property(x => x.LastError).HasMaxLength(200);
                e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            });

            modelBuilder.Entity<PlatformSetting>(e =>
            {
                e.ToTable("PlatformSettings");
                e.HasKey(x => x.Key);
                e.Property(x => x.Key).HasMaxLength(40);
                e.Property(x => x.ValueJson).HasMaxLength(8000).IsRequired();
                e.Property(x => x.ConcurrencyStamp).HasMaxLength(32).IsConcurrencyToken();
            });

            ConfigureHrmsPhase1Attendance(modelBuilder);
        }

        // ==========================================
        // HRMS Phase 1: attendance, shifts and device security
        // ==========================================

        private static void ConfigureHrmsPhase1Attendance(ModelBuilder modelBuilder)
        {
            // ---- D1/D2 shifts and assignments
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.Shift>(e =>
            {
                e.ToTable("Shifts");
                e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
                e.HasIndex(x => new { x.OrganizationId, x.IsDefault });
                e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.ShiftAssignment>(e =>
            {
                e.ToTable("ShiftAssignments");
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.EffectiveFrom });
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<TalentSphereAPI.Models.StaffAttendance.Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<EmployeeAttendance>()
                .HasOne<TalentSphereAPI.Models.StaffAttendance.Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);

            // ---- D3 work calendar
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.Holiday>(e =>
            {
                e.ToTable("Holidays");
                // A null DepartmentId (institute-wide) is not covered by MySQL uniqueness; the service checks it.
                e.HasIndex(x => new { x.OrganizationId, x.Date, x.DepartmentId }).IsUnique();
                e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.WeeklyOffPolicy>(e =>
            {
                e.ToTable("WeeklyOffPolicies");
                e.HasIndex(x => new { x.OrganizationId, x.IsDefault });
                e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.EmployeeWeeklyOff>(e =>
            {
                e.ToTable("EmployeeWeeklyOffs");
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.EffectiveFrom });
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne<TalentSphereAPI.Models.StaffAttendance.WeeklyOffPolicy>().WithMany().HasForeignKey(x => x.WeeklyOffPolicyId).OnDelete(DeleteBehavior.Restrict);
            });

            // ---- D4-D8 institute policy
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendancePolicy>(e =>
            {
                e.ToTable("AttendancePolicies");
                e.Property(x => x.OrganizationId).ValueGeneratedNever();
            });

            // ---- D4-D6 daily summaries and month locks
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceDaySummary>(e =>
            {
                e.ToTable("AttendanceDaySummaries");
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.Date }).IsUnique();
                e.HasIndex(x => new { x.OrganizationId, x.Date });
                e.Property(x => x.PayableFraction).HasPrecision(3, 2);
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceMonthLock>(e =>
            {
                e.ToTable("AttendanceMonthLocks");
                e.HasIndex(x => new { x.OrganizationId, x.Year, x.Month }).IsUnique();
            });

            // ---- Step 6 statement snapshots (S1) and the append-only month audit trail
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceMonthStatement>(e =>
            {
                e.ToTable("AttendanceMonthStatements");
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.Year, x.Month, x.ActiveKey }).IsUnique();
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.Year, x.Month, x.Version }).IsUnique();
                e.HasIndex(x => new { x.OrganizationId, x.Year, x.Month });
                foreach (var p in new[] { "BasePayableDays", "LateDeductionDays", "SandwichDeductionDays", "PayableDays" })
                    e.Property<decimal>(p).HasPrecision(6, 2);
                e.Property(x => x.PolicyJson).HasColumnType("text");
                e.Property(x => x.StatementJson).HasColumnType("longtext");
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceMonthEvent>(e =>
            {
                e.ToTable("AttendanceMonthEvents");
                e.HasIndex(x => new { x.OrganizationId, x.Year, x.Month, x.AtUtc });
                e.Property(x => x.DetailsJson).HasColumnType("text");
            });

            // ---- Phase 2: attendance correction requests, their evidence, and the append-only change history
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceCorrectionRequest>(e =>
            {
                e.ToTable("AttendanceCorrectionRequests");
                e.HasIndex(x => x.PendingKey).IsUnique();
                e.HasIndex(x => new { x.OrganizationId, x.Status });
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.Date });
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceCorrectionAttachment>(e =>
            {
                e.ToTable("AttendanceCorrectionAttachments");
                e.HasIndex(x => x.AttendanceCorrectionRequestId);
                e.HasOne<TalentSphereAPI.Models.StaffAttendance.AttendanceCorrectionRequest>().WithMany()
                    .HasForeignKey(x => x.AttendanceCorrectionRequestId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.AttendanceChangeLog>(e =>
            {
                e.ToTable("AttendanceChangeLogs");
                e.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.Date });
                e.HasIndex(x => x.CorrectionRequestId);
                e.Property(x => x.BeforeJson).HasColumnType("text");
                e.Property(x => x.AfterJson).HasColumnType("text");
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<EmployeeAttendance>().Property(x => x.Source).HasDefaultValue(AttendanceRecordSources.Punch);

            // ---- D8 staff devices and sessions
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.StaffDevice>(e =>
            {
                e.ToTable("StaffDevices");
                e.HasIndex(x => new { x.EmployeeId, x.DeviceIdHash }).IsUnique();
                e.HasIndex(x => new { x.OrganizationId, x.Status });
                e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<TalentSphereAPI.Models.StaffAttendance.StaffSession>(e =>
            {
                e.ToTable("staff_sessions");
                e.HasIndex(x => x.SessionId).IsUnique();
                e.HasIndex(x => new { x.UserId, x.EndedAt });
                e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            });
            modelBuilder.Entity<User>().Property(u => u.ActiveStaffSessionId).HasMaxLength(32);
            modelBuilder.Entity<EmployeeAttendance>(e =>
            {
                e.Property(x => x.CheckInIp).HasMaxLength(45);
                e.Property(x => x.CheckOutIp).HasMaxLength(45);
            });

            // ---- employment dates and D7 attendance mode
            modelBuilder.Entity<Employee>(e =>
            {
                e.Property(x => x.AttendanceMode).HasMaxLength(20).IsRequired()
                    .HasDefaultValue(TalentSphereAPI.Models.StaffAttendance.AttendanceModes.Office);
            });
        }
    }
}
