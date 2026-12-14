using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>
    /// Rate limits for the AI Interview Coach, per signed-in user (students in one lab share an IP address, so a
    /// per-IP limit would block a whole class). Answer submission can call the paid AI provider, so it has the
    /// tightest limit. Rejections use the shared 429 RATE_LIMITED response from <see cref="RateLimitPolicies"/>.
    /// Requires app.UseRateLimiter() after app.UseAuthentication(), so the user is known.
    /// </summary>
    public static class InterviewRateLimits
    {
        public const string Read = "interview-read";
        public const string Start = "interview-start";
        public const string Answer = "interview-answer";
        public const string MentorWrite = "interview-mentor-write";

        /// <summary>Any Interview Coach read: 120 per minute per user.</summary>
        public const int ReadPerMinute = 120;
        /// <summary>Starting interviews: 15 per hour per user.</summary>
        public const int StartsPerHour = 15;
        /// <summary>Answers and completions (an answer may call the AI): 40 per 10 minutes per user.</summary>
        public const int AnswersPerTenMinutes = 40;
        /// <summary>Saving mentor reviews: 60 per 10 minutes per mentor.</summary>
        public const int ReviewsPerTenMinutes = 60;

        public static IServiceCollection AddInterviewRateLimits(this IServiceCollection services) =>
            services.AddRateLimiter(options =>
            {
                options.AddPolicy(Read, http => RateLimitPartition.GetSlidingWindowLimiter(UserKey(http), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = ReadPerMinute, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0,
                }));
                options.AddPolicy(Start, http => Fixed(UserKey(http), StartsPerHour, TimeSpan.FromHours(1)));
                options.AddPolicy(Answer, http => Fixed(UserKey(http), AnswersPerTenMinutes, TimeSpan.FromMinutes(10)));
                options.AddPolicy(MentorWrite, http => Fixed(UserKey(http), ReviewsPerTenMinutes, TimeSpan.FromMinutes(10)));
            });

        private static RateLimitPartition<string> Fixed(string key, int permits, TimeSpan window) =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });

        /// <summary>"user:{role}:{id}" for a signed-in caller; the client IP otherwise (those requests are refused by [Authorize] anyway).</summary>
        public static string UserKey(HttpContext http)
        {
            var user = http.User;
            if (user.Identity?.IsAuthenticated == true)
            {
                var id = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
                if (!string.IsNullOrWhiteSpace(id))
                    return $"user:{user.FindFirstValue(ClaimTypes.Role) ?? "-"}:{id}";
            }
            return "ip:" + (http.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        }
    }
}
