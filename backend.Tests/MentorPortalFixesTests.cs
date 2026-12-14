using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.DTOs.EmployeeProfile;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using TalentSphereAPI.Validators;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Mentor portal fixes: mobile validation (7), PDF names (1, 3), batch counts (2), password change (9, 10).</summary>
    public class MentorPortalFixesTests
    {
        // ── Issue 7: Indian mobile number on PUT api/EmployeeProfile/personal ─────────────────
        [Theory]
        [InlineData("9876543210")]
        [InlineData("6000000000")]
        [InlineData(" 98765 43210 ")]
        [InlineData(null)]
        [InlineData("")]
        public void Valid_or_absent_mobile_numbers_pass(string? phone) =>
            Assert.True(new UpdatePersonalInfoDtoValidator().Validate(new UpdatePersonalInfoDto { PhoneNumber = phone }).IsValid);

        [Theory]
        [InlineData("12345")]
        [InlineData("98765432101")]
        [InlineData("5876543210")]
        [InlineData("98765abcde")]
        [InlineData("+919876543210")]
        public void Invalid_mobile_numbers_are_refused_with_a_clear_message(string phone)
        {
            var result = new UpdatePersonalInfoDtoValidator().Validate(new UpdatePersonalInfoDto { PhoneNumber = phone });
            Assert.False(result.IsValid);
            Assert.Contains("10-digit Indian mobile number", result.Errors.Single().ErrorMessage);
        }

        [Fact]
        public void Spaces_are_removed_before_the_number_is_stored() =>
            Assert.Equal("9876543210", UpdatePersonalInfoDtoValidator.NormalizeMobile(" 98765 43210 "));

        // ── Issues 1 & 3: a course PDF downloads under the name it was uploaded with ─────────
        [Fact]
        public void An_uploaded_pdf_keeps_its_original_name_for_download()
        {
            var stored = CourseService.StoredPdfName("Week 1 Notes.pdf");
            Assert.Matches("^[0-9a-f]{32}--Week 1 Notes\\.pdf$", stored);
            Assert.Equal("Week 1 Notes.pdf", CourseService.DownloadPdfName(stored, "React"));
        }

        [Theory]
        [InlineData("../../etc/passwd.pdf", "passwd.pdf")]
        [InlineData("a<b>:c?.pdf", "abc.pdf")]
        public void Unsafe_characters_never_reach_the_stored_or_downloaded_name(string uploaded, string expected)
        {
            var stored = CourseService.StoredPdfName(uploaded);
            Assert.DoesNotContain("/", stored);
            Assert.DoesNotContain("..", stored);
            Assert.Equal(expected, CourseService.DownloadPdfName(stored, "React"));
        }

        [Fact]
        public void A_pdf_stored_before_this_change_downloads_under_the_course_name() =>
            Assert.Equal("React.js.pdf", CourseService.DownloadPdfName("c573107e-bcd4-43fe-9a1c-d8cb12e1924e.pdf", "React.js"));

        // ── Issue 2: one definition of a batch's students ───────────────────────────────────
        // Org 1, mentor 1: batch 100 has students 1, 2 and 3 (student 2 twice, student 3 deleted,
        // student 4 inactive); batch 101 has students 1 and 5; student 6 only has the legacy
        // Students.BatchId pointing at 100. Org 2 batch 200 has student 7.
        private static void SeedBatches(TestHarness h)
        {
            var db = h.Db;
            db.Users.Add(new User { UserId = 900, OrganizationId = 1, Email = "mentor@test", Role = UserRole.Mentor, FirstName = "M", LastName = "One" });
            db.Mentors.Add(new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 1, Email = "mentor@test", FirstName = "M", LastName = "One" });
            db.Batches.Add(new Batch { BatchId = 101, OrganizationId = 1, CourseId = 10, BatchName = "B2", MentorId = 1, Capacity = 10, Status = BatchStatus.Active });
            Student S(int id, int org, int batch, bool deleted = false) => new() { StudentId = id, OrganizationId = org, CourseId = org == 1 ? 10 : 20, BatchId = batch, FirstName = $"S{id}", Email = $"s{id}@test", IsDeleted = deleted };
            db.Students.AddRange(S(1, 1, 100), S(2, 1, 100), S(3, 1, 100, deleted: true), S(4, 1, 100), S(5, 1, 101), S(6, 1, 100), S(7, 2, 200));
            var id = 1;
            StudentEnrollment E(int student, int batch, int org = 1, bool active = true) => new() { EnrollmentId = id++, OrganizationId = org, StudentId = student, BatchId = batch, CourseId = org == 1 ? 10 : 20, IsActive = active };
            db.StudentEnrollments.AddRange(E(1, 100), E(2, 100), E(2, 100), E(3, 100), E(4, 100, active: false), E(1, 101), E(5, 101), E(7, 200, org: 2));
            db.SaveChanges();
            db.ChangeTracker.Clear();
        }

        private static ITenantContext Tenant(int org)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(org);
            return tenant.Object;
        }

        [Fact]
        public async Task Batch_counts_are_distinct_active_enrolled_students_of_the_organization()
        {
            using var h = new TestHarness();
            SeedBatches(h);
            var counts = await BatchStudentCounts.PerBatchAsync(h.FreshContext(), 1, new[] { 100, 101, 200 });
            Assert.Equal(2, counts[100]);  // students 1, 2 (duplicate row, deleted, inactive and legacy-only excluded)
            Assert.Equal(2, counts[101]);
            Assert.Equal(0, counts[200]);  // another organization's batch
            var db = h.FreshContext();
            var total = await BatchStudentCounts.AcrossBatchesAsync(db, 1, db.Batches.Where(b => b.MentorId == 1 && b.OrganizationId == 1).Select(b => b.BatchId));
            Assert.Equal(3, total);         // student 1 is in both batches and counts once
        }

        [Fact]
        public async Task The_roster_lists_each_student_once_and_matches_its_count()
        {
            using var h = new TestHarness();
            SeedBatches(h);
            var roster = await new StudentBatchRepository(h.FreshContext(), Tenant(1)).GetStudentsByBatchIdAsync(100);
            Assert.NotNull(roster);
            Assert.Equal(new[] { 1, 2 }, roster!.Students.Select(s => s.StudentId).OrderBy(x => x));
            Assert.Equal(2, roster.EnrolledStudents);
            Assert.Null(await new StudentBatchRepository(h.FreshContext(), Tenant(2)).GetStudentsByBatchIdAsync(100));
        }

        [Fact]
        public async Task Mentor_batch_cards_and_total_use_the_roster_definition_on_every_page()
        {
            using var h = new TestHarness();
            SeedBatches(h);
            var repository = new MentorDashboardRepository(h.FreshContext());
            var firstPage = await repository.GetMentorBatchesAsync(900, 1, 1, null, null);
            var secondPage = await repository.GetMentorBatchesAsync(900, 2, 1, null, null);
            var cards = firstPage.Batches.Concat(secondPage.Batches).ToDictionary(b => b.BatchId, b => b.StudentCount);
            Assert.Equal(2, cards[100]);
            Assert.Equal(2, cards[101]);
            Assert.Equal(3, firstPage.TotalStudents);
            Assert.Equal(3, secondPage.TotalStudents);
            var roster = await new StudentBatchRepository(h.FreshContext(), Tenant(1)).GetStudentsByBatchIdAsync(100);
            Assert.Equal(roster!.EnrolledStudents, cards[100]);
        }

        // ── Issues 9 & 10: the current password is verified and the new one is saved ─────────
        [Fact]
        public async Task A_wrong_current_password_changes_nothing()
        {
            using var h = new TestHarness();
            var original = BCrypt.Net.BCrypt.HashPassword("Old-pass1");
            h.Db.Users.Add(new User { UserId = 901, OrganizationId = 1, Email = "m2@test", Role = UserRole.Mentor, PasswordHash = original });
            await h.Db.SaveChangesAsync();
            Assert.False(await new AuthRepository(h.FreshContext()).ChangePasswordAsync(901, "Wrong-pass1", "New-pass1"));
            Assert.Equal(original, (await h.FreshContext().Users.SingleAsync(u => u.UserId == 901)).PasswordHash);
        }

        [Fact]
        public async Task A_correct_change_is_persisted_so_the_new_password_works_and_the_old_one_does_not()
        {
            using var h = new TestHarness();
            h.Db.Users.Add(new User { UserId = 902, OrganizationId = 1, Email = "m3@test", Role = UserRole.Mentor, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Old-pass1") });
            await h.Db.SaveChangesAsync();
            Assert.True(await new AuthRepository(h.FreshContext()).ChangePasswordAsync(902, "Old-pass1", "New-pass1"));
            var saved = (await h.FreshContext().Users.SingleAsync(u => u.UserId == 902)).PasswordHash;
            Assert.True(BCrypt.Net.BCrypt.Verify("New-pass1", saved));
            Assert.False(BCrypt.Net.BCrypt.Verify("Old-pass1", saved));
        }

        [Fact]
        public async Task A_deleted_user_cannot_change_a_password()
        {
            using var h = new TestHarness();
            h.Db.Users.Add(new User { UserId = 903, OrganizationId = 1, Email = "m4@test", Role = UserRole.Mentor, PasswordHash = BCrypt.Net.BCrypt.HashPassword("Old-pass1"), IsDeleted = true });
            await h.Db.SaveChangesAsync();
            Assert.False(await new AuthRepository(h.FreshContext()).ChangePasswordAsync(903, "Old-pass1", "New-pass1"));
        }
    }
}
