using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs.Career;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Career;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// AI Career Intelligence, Phase 1: a student's own career profile. Seeded (on top of the harness):
    /// students 501 and 502 in org 1 "KINI", 601 in org 2 "Other", 503 deleted in org 1.
    /// </summary>
    public class CareerProfileTests
    {
        private static readonly DateTime Now = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc);

        private static TestHarness Harness()
        {
            var h = new TestHarness();
            using var db = h.FreshContext();
            Student S(int id, int org, bool deleted = false) => new()
            {
                StudentId = id, OrganizationId = org, FirstName = $"S{id}", Email = $"s{id}@test", Phone = "9",
                CourseId = 10, BatchId = 100, PasswordHash = "x", IsDeleted = deleted,
            };
            db.Students.AddRange(S(501, 1), S(502, 1), S(601, 2), S(503, 1, deleted: true));
            db.SaveChanges();
            return h;
        }

        private static CareerProfileService Service(TestHarness h) => new(h.FreshContext(), () => Now);

        private static CareerProfileInput Full() => new()
        {
            Education = "  Bachelor's degree ", Qualification = "B.Tech, Computer Science", College = "JNTU Hyderabad", GraduationYear = 2025,
            ExperienceYears = 0, CurrentRole = "Student",
            TechnicalSkills = new() { "REST APIs", " SQL ", "sql", "Data structures", "" },
            ProgrammingLanguages = new() { "C#", "JavaScript" },
            Frameworks = new() { "React", "ASP.NET Core" },
            Tools = new() { "Git", "Docker" },
            Projects = new() { new() { Title = "Kini clone", Description = "LMS", Technologies = new() { "React" }, Link = "https://github.com/x/y" } },
            Certifications = new() { new() { Name = "AZ-900", Issuer = "Microsoft", Year = 2025 } },
            Goals = new() { new() { TargetRole = "Full Stack Developer", Timeframe = "0-6 months" }, new() { TargetRole = "Cloud Engineer", Timeframe = "1-2 years" } },
            PreferredTechnologies = new() { ".NET", "React" },
            PreferredLocations = new() { "Hyderabad" },
            WorkMode = "hybrid", ExpectedSalaryMin = 400000, ExpectedSalaryMax = 600000,
            CareerInterests = new() { "Web development" },
        };

        [Fact]
        public async Task Create_stores_cleaned_values_and_get_returns_them()
        {
            using var h = Harness();
            var created = await Service(h).CreateAsync(501, 1, Full());

            var got = await Service(h).GetAsync(501, 1);
            Assert.Equal(created.Id, got.Id);
            Assert.Equal("Bachelor's degree", got.Education);
            Assert.Equal(new[] { "REST APIs", "SQL", "Data structures" }, got.TechnicalSkills);   // trimmed, duplicates and blanks dropped
            Assert.Equal("Hybrid", got.WorkMode);
            Assert.Equal("INR", got.SalaryCurrency);
            Assert.Equal(0m, got.ExperienceYears);
            Assert.Equal("Kini clone", Assert.Single(got.Projects).Title);
            Assert.Equal(new[] { "Full Stack Developer", "Cloud Engineer" }, got.Goals.Select(g => g.TargetRole));
            Assert.True(got.Goals[0].IsPrimary);    // the first goal becomes primary when none is chosen
            Assert.False(got.Goals[1].IsPrimary);

            var row = await h.FreshContext().CareerProfiles.SingleAsync();
            Assert.Equal(501, row.StudentId);
            Assert.Equal(1, row.OrganizationId);
            Assert.Equal(Now, row.CreatedAt);
        }

        [Fact]
        public async Task A_second_create_is_refused_with_409()
        {
            using var h = Harness();
            await Service(h).CreateAsync(501, 1, Full());
            var ex = await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).CreateAsync(501, 1, Full()));
            Assert.Equal(409, ex.StatusCode);
            Assert.Equal(1, await h.FreshContext().CareerProfiles.CountAsync());
        }

        [Fact]
        public async Task Without_a_profile_get_and_update_are_404_and_completion_is_zero()
        {
            using var h = Harness();
            Assert.Equal(404, (await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).GetAsync(501, 1))).StatusCode);
            Assert.Equal(404, (await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).UpdateAsync(501, 1, Full()))).StatusCode);

            var completion = await Service(h).GetCompletionAsync(501, 1);
            Assert.False(completion.HasProfile);
            Assert.Equal(0, completion.Percent);
            Assert.Equal(100, completion.Max);
            Assert.Equal("Set a target job role", completion.NextSteps[0]);
            Assert.False(await h.FreshContext().CareerProfiles.AnyAsync());
        }

        [Fact]
        public async Task Invalid_values_are_refused_with_field_errors_and_nothing_is_saved()
        {
            using var h = Harness();
            var bad = Full();
            bad.GraduationYear = 1900;
            bad.ExperienceYears = 60;
            bad.WorkMode = "Moon";
            bad.ExpectedSalaryMin = 900000;
            bad.ExpectedSalaryMax = 100;
            bad.SalaryCurrency = "rupees";
            bad.Projects![0].Title = " ";
            bad.Projects[0].Link = "javascript:alert(1)";
            bad.Certifications![0].Year = 1970;
            bad.Goals![0].IsPrimary = true;
            bad.Goals[1].IsPrimary = true;
            bad.TechnicalSkills!.Add(new string('x', 51));

            var ex = await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).CreateAsync(501, 1, bad));
            Assert.Equal(400, ex.StatusCode);
            foreach (var field in new[] { "graduationYear", "experienceYears", "workMode", "expectedSalaryMax", "salaryCurrency",
                         "projects[0].title", "projects[0].link", "certifications[0].year", "goals", "technicalSkills" })
                Assert.True(ex.Errors.ContainsKey(field), $"missing error for {field}");
            Assert.False(await h.FreshContext().CareerProfiles.AnyAsync());
        }

        [Fact]
        public async Task Duplicate_target_roles_and_too_many_goals_are_refused()
        {
            using var h = Harness();
            var dupes = Full();
            dupes.Goals = new() { new() { TargetRole = "Data Analyst" }, new() { TargetRole = "data analyst" } };
            Assert.True((await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).CreateAsync(501, 1, dupes))).Errors.ContainsKey("goals"));

            var many = Full();
            many.Goals = Enumerable.Range(1, 6).Select(i => new CareerGoalDto { TargetRole = $"Role {i}" }).ToList();
            Assert.True((await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).CreateAsync(501, 1, many))).Errors.ContainsKey("goals"));
        }

        [Fact]
        public async Task Update_replaces_the_profile_keeps_returned_goals_and_removes_the_rest()
        {
            using var h = Harness();
            var created = await Service(h).CreateAsync(501, 1, Full());
            await Service(h).CreateAsync(502, 1, Full());
            var keptId = created.Goals[1].Id;

            var change = Full();
            change.TechnicalSkills = new() { "Kubernetes" };
            change.Certifications = new();
            change.Goals = new()
            {
                new() { Id = keptId, TargetRole = "Cloud Engineer", Timeframe = "6-12 months", IsPrimary = true },
                new() { TargetRole = "DevOps Engineer" },
            };
            var updated = await Service(h).UpdateAsync(501, 1, change);

            Assert.Equal(new[] { "Kubernetes" }, updated.TechnicalSkills);
            Assert.Empty(updated.Certifications);
            Assert.Equal(keptId, updated.Goals[0].Id);
            Assert.Equal("6-12 months", updated.Goals[0].Timeframe);
            Assert.True(updated.Goals[0].IsPrimary);
            Assert.Equal("DevOps Engineer", updated.Goals[1].TargetRole);
            Assert.DoesNotContain(created.Goals[0].Id, updated.Goals.Select(g => g.Id));

            using var db = h.FreshContext();
            Assert.Equal(2, await db.CareerGoals.CountAsync(g => g.CareerProfileId == created.Id));
            // The other student's profile is untouched.
            var other = await Service(h).GetAsync(502, 1);
            Assert.Equal(3, other.TechnicalSkills.Count);
            Assert.Equal(2, other.Goals.Count);
        }

        [Fact]
        public async Task A_goal_id_from_another_profile_is_treated_as_a_new_goal()
        {
            using var h = Harness();
            var mine = await Service(h).CreateAsync(501, 1, Full());
            var theirs = await Service(h).CreateAsync(502, 1, Full());

            var change = Full();
            change.Goals = new() { new() { Id = theirs.Goals[0].Id, TargetRole = "Hijack" } };
            var updated = await Service(h).UpdateAsync(501, 1, change);

            Assert.NotEqual(theirs.Goals[0].Id, updated.Goals.Single().Id);
            Assert.Equal("Full Stack Developer", (await Service(h).GetAsync(502, 1)).Goals[0].TargetRole);
            Assert.NotEqual(mine.Goals[0].Id, updated.Goals.Single().Id);
        }

        [Theory]
        [InlineData(601, 1)]   // a student of another institute claiming org 1
        [InlineData(503, 1)]   // a deleted student
        [InlineData(999, 1)]   // no such student
        [InlineData(0, 1)]     // token without a StudentId claim
        public async Task Students_outside_the_token_organization_are_refused(int studentId, int orgId)
        {
            using var h = Harness();
            var ex = await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).CreateAsync(studentId, orgId, Full()));
            Assert.Equal(403, ex.StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<CareerProfileException>(() => Service(h).GetCompletionAsync(studentId, orgId))).StatusCode);
            Assert.False(await h.FreshContext().CareerProfiles.AnyAsync());
        }

        [Fact]
        public async Task Completion_is_weighted_and_reaches_100_only_when_everything_is_filled()
        {
            using var h = Harness();
            await Service(h).CreateAsync(501, 1, Full());
            var full = await Service(h).GetCompletionAsync(501, 1);
            Assert.True(full.HasProfile);
            Assert.Equal(100, full.Percent);
            Assert.Empty(full.NextSteps);

            var partial = new CareerProfileInput
            {
                Education = "Bachelor's degree", Qualification = "B.Sc", College = "Osmania", GraduationYear = 2024,
                TechnicalSkills = new() { "SQL", "Excel", "Power BI" },
            };
            await Service(h).CreateAsync(502, 1, partial);
            var c = await Service(h).GetCompletionAsync(502, 1);
            Assert.Equal(30, c.Percent);   // education 20 + three skills 10
            Assert.Equal(100, c.Sections.Single(s => s.Key == "education").Percent);
            Assert.Equal(40, c.Sections.Single(s => s.Key == "skills").Percent);
            Assert.Equal(0, c.Sections.Single(s => s.Key == "preferences").Earned);
            Assert.Equal(new[] { "Set a target job role", "Add your current experience", "Add a project" }, c.NextSteps.Take(3));
        }

        // ── Controller ──────────────────────────────────────────────────────────────────────────────

        private static CareerProfileController Controller(TestHarness h, params Claim[] claims) =>
            new(Service(h))
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) },
                },
            };

        private static Claim[] StudentClaims(int studentId, int orgId) =>
            new[] { new Claim(ClaimTypes.Role, "Student"), new Claim("StudentId", studentId.ToString()), new Claim("OrganizationId", orgId.ToString()) };

        [Fact]
        public void Controller_is_for_students_only_and_takes_no_ids_from_the_request()
        {
            var type = typeof(CareerProfileController);
            Assert.Equal("api/career/profile", type.GetCustomAttribute<RouteAttribute>()!.Template);
            Assert.Equal("Student", type.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
            foreach (var method in new[] { "Create", "Get", "Update", "Completion" })
                Assert.DoesNotContain(type.GetMethod(method)!.GetParameters(), p => p.Name!.Contains("id", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(typeof(CareerProfileInput).GetProperties(), p => p.Name.Contains("Student") || p.Name.Contains("Organization"));
            Assert.NotNull(type.GetMethod("Create")!.GetCustomAttribute<HttpPostAttribute>());
            Assert.NotNull(type.GetMethod("Update")!.GetCustomAttribute<HttpPutAttribute>());
            Assert.Equal("completion", type.GetMethod("Completion")!.GetCustomAttribute<HttpGetAttribute>()!.Template);
        }

        [Fact]
        public async Task Controller_uses_the_token_identity_and_returns_real_status_codes()
        {
            using var h = Harness();
            var api = Controller(h, StudentClaims(501, 1));

            Assert.Equal(404, Assert.IsType<ObjectResult>(await api.Get(default)).StatusCode);
            Assert.Equal(201, Assert.IsType<ObjectResult>(await api.Create(Full(), default)).StatusCode);
            Assert.Equal(409, Assert.IsType<ObjectResult>(await api.Create(Full(), default)).StatusCode);
            Assert.IsType<OkObjectResult>(await api.Get(default));
            var bad = Full();
            bad.WorkMode = "Moon";
            Assert.Equal(400, Assert.IsType<ObjectResult>(await api.Update(bad, default)).StatusCode);
            Assert.IsType<OkObjectResult>(await api.Completion(default));

            Assert.Equal(501, (await h.FreshContext().CareerProfiles.SingleAsync()).StudentId);
            // Another institute's student with a forged org claim gets nothing.
            Assert.Equal(403, Assert.IsType<ObjectResult>(await Controller(h, StudentClaims(601, 1)).Get(default)).StatusCode);
        }
    }
}
