using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TalentSphereAPI.Services.Assistant;
using TalentSphereAPI.Services.Interview;
using System.Threading.RateLimiting;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// Kini AI Copilot for students, mentors and organization admins. The caller's role, ids and organization are
    /// resolved on the server from the token; the request body carries only the message, the current route and an
    /// optional suggestion id. Sending a message streams server-sent events (start, status, tool, blocks, delta,
    /// done, error); closing the connection stops the answer.
    /// </summary>
    [ApiController]
    [Route("api/v1/assistant")]
    [Authorize(Roles = "Student,Mentor,OrganizationAdmin")]
    [EnableRateLimiting(AssistantRateLimits.Read)]
    public class AssistantController : ControllerBase
    {
        private readonly IAssistantCallerResolver _callers;
        private readonly IAssistantService _assistant;
        private readonly ILogger<AssistantController> _logger;

        public AssistantController(IAssistantCallerResolver callers, IAssistantService assistant, ILogger<AssistantController> logger)
        {
            _callers = callers;
            _assistant = assistant;
            _logger = logger;
        }

        private static IActionResult Ok<T>(string message, T data) => new OkObjectResult(new { success = true, message, data });

        private async Task<IActionResult> Run(Func<AssistantCaller, Task<IActionResult>> action)
        {
            try
            {
                return await action(await _callers.ResolveAsync(User, HttpContext.RequestAborted));
            }
            catch (AssistantException ex)
            {
                return StatusCode(ex.StatusCode, new { success = false, code = ex.Code, message = ex.Message, data = (object?)null });
            }
        }

        [HttpGet("profile")]
        public Task<IActionResult> Profile([FromQuery] string? route) =>
            Run(async c => Ok("Assistant profile retrieved.", await _assistant.ProfileAsync(c, route, HttpContext.RequestAborted)));

        [HttpGet("conversations")]
        public Task<IActionResult> Conversations() =>
            Run(async c => Ok("Conversations retrieved.", await _assistant.ListAsync(c, HttpContext.RequestAborted)));

        [HttpPost("conversations")]
        [EnableRateLimiting(AssistantRateLimits.Send)]
        public Task<IActionResult> Create() =>
            Run(async c => Ok("Conversation created.", await _assistant.CreateAsync(c, HttpContext.RequestAborted)));

        [HttpGet("conversations/{conversationId:int}")]
        public Task<IActionResult> Conversation(int conversationId) =>
            Run(async c => Ok("Conversation retrieved.", await _assistant.GetAsync(c, conversationId, HttpContext.RequestAborted)));

        [HttpDelete("conversations/{conversationId:int}")]
        public Task<IActionResult> Delete(int conversationId) =>
            Run(async c => { await _assistant.DeleteAsync(c, conversationId, HttpContext.RequestAborted); return Ok("Conversation cleared.", (object?)null); });

        [HttpPut("messages/{messageId:int}/feedback")]
        public Task<IActionResult> Feedback(int messageId, [FromBody] AssistantFeedbackInput input) =>
            Run(async c => Ok("Feedback saved.", await _assistant.FeedbackAsync(c, messageId, input?.Value ?? 0, HttpContext.RequestAborted)));

        [HttpPost("conversations/{conversationId:int}/messages")]
        [EnableRateLimiting(AssistantRateLimits.Send)]
        public Task Send(int conversationId, [FromBody] AssistantSendInput input) =>
            Stream((caller, emit, ct) => _assistant.SendAsync(caller, conversationId, input ?? new AssistantSendInput(), emit, ct));

        [HttpPost("conversations/{conversationId:int}/messages/{messageId:int}/regenerate")]
        [EnableRateLimiting(AssistantRateLimits.Send)]
        public Task Regenerate(int conversationId, int messageId, [FromBody] AssistantSendInput? input) =>
            Stream((caller, emit, ct) => _assistant.RegenerateAsync(caller, conversationId, messageId, input?.Route, emit, ct));

        /// <summary>
        /// Runs a turn as an event stream. Errors found before the first event (bad input, unknown conversation)
        /// are returned as a normal JSON error with their status code.
        /// </summary>
        private async Task Stream(Func<AssistantCaller, AssistantEmit, CancellationToken, Task> turn)
        {
            var ct = HttpContext.RequestAborted;
            var started = false;
            async Task Emit(string name, object payload)
            {
                if (!started)
                {
                    started = true;
                    Response.StatusCode = 200;
                    Response.ContentType = "text/event-stream; charset=utf-8";
                    Response.Headers.CacheControl = "no-cache";
                    Response.Headers["X-Accel-Buffering"] = "no";
                }
                await Response.WriteAsync($"event: {name}\ndata: {JsonSerializer.Serialize(payload, AssistantServiceJson.Options)}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }

            try
            {
                var caller = await _callers.ResolveAsync(User, ct);
                await turn(caller, Emit, ct);
            }
            catch (AssistantException ex) when (!started)
            {
                Response.StatusCode = ex.StatusCode;
                await Response.WriteAsJsonAsync(new { success = false, code = ex.Code, message = ex.Message, data = (object?)null }, CancellationToken.None);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // The user stopped the answer or left; what was written is already saved.
            }
            catch (Exception ex) when (started && !ct.IsCancellationRequested)
            {
                _logger.LogError(ex, "Copilot stream failed.");
                var (code, message) = ex is AssistantException a ? (a.Code, a.Message) : ("ASSISTANT_FAILED", "Something went wrong while answering. Please try again.");
                await Response.WriteAsync($"event: error\ndata: {JsonSerializer.Serialize(new { code, message }, AssistantServiceJson.Options)}\n\n", CancellationToken.None);
            }
        }
    }

    internal static class AssistantServiceJson
    {
        public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    }

    /// <summary>Per-user Copilot limits (same partition key as the Interview Coach: the signed-in user, not the shared IP).</summary>
    public static class AssistantRateLimits
    {
        public const string Read = "assistant-read";
        public const string Send = "assistant-send";
        public const int ReadsPerMinute = 120;
        /// <summary>Messages (each may call the paid AI provider twice): 30 per 10 minutes per user.</summary>
        public const int SendsPerTenMinutes = 30;

        public static IServiceCollection AddAssistantRateLimits(this IServiceCollection services) =>
            services.AddRateLimiter(options =>
            {
                options.AddPolicy(Read, http => RateLimitPartition.GetSlidingWindowLimiter(InterviewRateLimits.UserKey(http), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = ReadsPerMinute, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0,
                }));
                options.AddPolicy(Send, http => RateLimitPartition.GetFixedWindowLimiter(InterviewRateLimits.UserKey(http), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = SendsPerTenMinutes, Window = TimeSpan.FromMinutes(10), QueueLimit = 0,
                }));
            });
    }
}
