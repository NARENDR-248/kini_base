using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Moq;
using TalentSphereAPI.DTOs.Employee;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interfaces;
using Xunit;
using ProfileRow = TalentSphereAPI.Models.EmployeeProfile.EmployeeProfile;

namespace TalentSphereAPI.Tests
{
    /// <summary>Organization employee API: joining date / designation are saved to and read from EmployeeProfiles.</summary>
    public class EmployeeJoiningDateTests
    {
        private static Employee Mentor(int id = 10) => new()
        {
            EmployeeId = id, OrganizationId = 1, FirstName = "kadiveti", LastName = "narendra",
            Email = "k@example.com", Phone = "7281772187", Role = "Mentor", Status = "Active", EmployeeType = "Full-time"
        };

        private static EmployeeService Service(TestHarness h, Employee employee)
        {
            var repo = new Mock<IEmployeeRepository>();
            repo.Setup(r => r.GetByIdAsync(employee.EmployeeId)).ReturnsAsync(employee);
            repo.Setup(r => r.UpdateAsync(It.IsAny<Employee>())).ReturnsAsync((Employee e) => e);
            return new EmployeeService(repo.Object, Mock.Of<IEmailService>(), Mock.Of<INotificationService>(),
                Mock.Of<IJwtService>(), Mock.Of<IAuthRepository>(), new ConfigurationBuilder().Build(), h.FreshContext());
        }

        private static UpdateEmployeeDto Update(DateTime? joining, string? designation = null) => new()
        {
            FirstName = "kadiveti", LastName = "narendra", Email = "k@example.com", Phone = "7281772187",
            Role = "Mentor", Status = "Active", EmployeeType = "Full-time", JoiningDate = joining, Designation = designation
        };

        [Fact]
        public async Task Update_saves_the_joining_date_on_a_new_profile_and_returns_it()
        {
            using var h = new TestHarness();
            var employee = Mentor();

            // The frontend sends the chosen calendar day as UTC midnight.
            var result = await Service(h, employee).UpdateAsync(10, Update(DateTime.Parse("2026-11-03T00:00:00.000Z").ToUniversalTime(), "Mentor"));

            Assert.Equal(new DateTime(2026, 11, 3), result!.JoiningDate!.Value.Date);
            Assert.Equal("Mentor", result.Designation);
            await using var db = h.FreshContext();
            var profile = await db.EmployeeProfiles.SingleAsync(p => p.EmployeeId == 10);
            Assert.Equal("P10", profile.EmployeeCode);
            Assert.Equal(new DateTime(2026, 11, 3), profile.JoiningDate);
        }

        [Fact]
        public async Task Update_without_a_date_keeps_the_existing_joining_date()
        {
            using var h = new TestHarness();
            h.Db.EmployeeProfiles.Add(new ProfileRow { OrganizationId = 1, EmployeeId = 10, EmployeeCode = "P10", JoiningDate = new DateTime(2025, 6, 1) });
            h.Db.SaveChanges();

            var result = await Service(h, Mentor()).UpdateAsync(10, Update(null));
            Assert.Equal(new DateTime(2025, 6, 1), result!.JoiningDate);
            await using var db = h.FreshContext();
            Assert.Equal(1, await db.EmployeeProfiles.CountAsync(p => p.EmployeeId == 10));   // no duplicate profile
        }

        [Fact]
        public async Task Get_by_id_reads_the_joining_date_from_the_profile()
        {
            using var h = new TestHarness();
            h.Db.EmployeeProfiles.Add(new ProfileRow { OrganizationId = 1, EmployeeId = 10, EmployeeCode = "P10", JoiningDate = new DateTime(2024, 1, 15), Designation = "Senior Mentor" });
            h.Db.SaveChanges();

            var result = await Service(h, Mentor()).GetByIdAsync(10);
            Assert.Equal(new DateTime(2024, 1, 15), result!.JoiningDate);
            Assert.Equal("Senior Mentor", result.Designation);
        }
    }
}
