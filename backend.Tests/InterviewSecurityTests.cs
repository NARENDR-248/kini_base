using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interview;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>AI Interview Coach, Phase 9: rate limits and endpoint protection.</summary>
    public class InterviewSecurityTests
    {
        // ── Every endpoint is protected by role and rate limit ─────────────────────────────────────

        private static IEnumerable<MethodInfo> Actions(Type controller) =>
            controller.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes().Any(a => a is Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute));

        private static string Policy(MethodInfo action) =>
            (action.GetCustomAttribute<EnableRateLimitingAttribute>() ?? action.DeclaringType!.GetCustomAttribute<EnableRateLimitingAttribute>())!.PolicyName!;

        [Fact]
        public void Every_interview_endpoint_needs_its_role_and_has_a_rate_limit_with_the_ai_calls_limited_hardest()
        {
            foreach (var (controller, role) in new[] { (typeof(InterviewController), "Student"), (typeof(MentorInterviewController), "Mentor") })
            {
                Assert.Equal(role, controller.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
                Assert.NotNull(controller.GetCustomAttribute<EnableRateLimitingAttribute>());
                foreach (var action in Actions(controller))
                {
                    Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>());
                    Assert.Null(action.GetCustomAttribute<DisableRateLimitingAttribute>());
                }
            }

            var student = Actions(typeof(InterviewController)).ToDictionary(a => a.Name);
            Assert.Equal(InterviewRateLimits.Start, Policy(student[nameof(InterviewController.Start)]));
            Assert.Equal(InterviewRateLimits.Answer, Policy(student[nameof(InterviewController.Answer)]));
            Assert.Equal(InterviewRateLimits.Answer, Policy(student[nameof(InterviewController.Complete)]));
            Assert.Equal(InterviewRateLimits.Read, Policy(student[nameof(InterviewController.Report)]));
            var mentor = Actions(typeof(MentorInterviewController)).ToDictionary(a => a.Name);
            Assert.Equal(InterviewRateLimits.MentorWrite, Policy(mentor[nameof(MentorInterviewController.SaveReview)]));
            Assert.Equal(InterviewRateLimits.Read, Policy(mentor[nameof(MentorInterviewController.Students)]));
        }

        [Fact]
        public void The_limit_key_is_the_signed_in_user_not_the_shared_ip_address()
        {
            HttpContext Ctx(string? role, string? id, string ip = "10.0.0.5")
            {
                var http = new DefaultHttpContext();
                http.Connection.RemoteIpAddress = IPAddress.Parse(ip);
                if (role != null)
                    http.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, role), new Claim(ClaimTypes.NameIdentifier, id!) }, "test"));
                return http;
            }
            Assert.Equal("user:Student:15", InterviewRateLimits.UserKey(Ctx("Student", "15")));
            Assert.NotEqual(InterviewRateLimits.UserKey(Ctx("Student", "15")), InterviewRateLimits.UserKey(Ctx("Student", "16")));   // same lab IP, separate limits
            Assert.NotEqual(InterviewRateLimits.UserKey(Ctx("Student", "15")), InterviewRateLimits.UserKey(Ctx("Mentor", "15")));
            Assert.Equal("ip:10.0.0.5", InterviewRateLimits.UserKey(Ctx(null, null)));
        }

        // ── The policies, running in a real pipeline ───────────────────────────────────────────────

        /// <summary>Signs the request in as the user named in the X-Test-User header ("role:id").</summary>
        private sealed class HeaderAuth : AuthenticationHandler<AuthenticationSchemeOptions>
        {
            public HeaderAuth(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e) : base(o, l, e) { }

            protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            {
                var value = Request.Headers["X-Test-User"].ToString();
                if (string.IsNullOrEmpty(value)) return Task.FromResult(AuthenticateResult.NoResult());
                var parts = value.Split(':');
                var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, parts[0]), new Claim(ClaimTypes.NameIdentifier, parts[1]) }, "test");
                return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), "test")));
            }
        }

        [Fact]
        public async Task Starting_interviews_is_limited_per_user_with_a_429_and_other_users_are_unaffected()
        {
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, HeaderAuth>("test", null);
            builder.Services.AddAuthorization();
            builder.Services.AddPublicEnrollmentRateLimits();   // the shared 429 response
            builder.Services.AddInterviewRateLimits();
            await using var app = builder.Build();
            // Same order as Program.cs: the limiter runs after authentication.
            app.UseAuthentication();
            app.UseRateLimiter();
            app.UseAuthorization();
            app.MapPost("/start", () => Results.Ok()).RequireAuthorization().RequireRateLimiting(InterviewRateLimits.Start);
            await app.StartAsync();
            var url = app.Urls.First() + "/start";

            using var client = new HttpClient();
            Task<HttpResponseMessage> Post(string user)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("X-Test-User", user);
                return client.SendAsync(request);
            }

            for (var i = 0; i < InterviewRateLimits.StartsPerHour; i++)
                Assert.Equal(HttpStatusCode.OK, (await Post("Student:15")).StatusCode);

            var refused = await Post("Student:15");
            Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
            Assert.Contains("RATE_LIMITED", await refused.Content.ReadAsStringAsync());
            Assert.True(refused.Headers.RetryAfter is not null || refused.Headers.Contains("Retry-After"));

            // Another student behind the same IP address still gets in.
            Assert.Equal(HttpStatusCode.OK, (await Post("Student:16")).StatusCode);
            await app.StopAsync();
        }
    }
}
