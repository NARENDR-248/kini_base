using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Interview;
using TalentSphereAPI.Models.Interview;

namespace TalentSphereAPI.Services.Interview
{
    /// <summary>
    /// AI Interview Coach, Phase 8: mentor reviews. A mentor keeps one review per interview: a private comment,
    /// a "reviewed" mark and an optional recommendation for the student's next interview. Callers must already have
    /// checked that the student is assigned to the mentor (see MentorInterviewController); every method also scopes
    /// to the mentor's organization. Students see the reviewed mark and the recommendation, never the comment.
    /// </summary>
    public interface IInterviewMentorService
    {
        Task<MentorSessionsPageDto> GetStudentSessionsAsync(InterviewMentor mentor, int studentId, int page, int pageSize, CancellationToken ct = default);
        Task<MentorInterviewReviewDto> GetReviewAsync(InterviewMentor mentor, int sessionId, CancellationToken ct = default);
        Task<MentorInterviewReviewDto> SaveReviewAsync(InterviewMentor mentor, int sessionId, SaveMentorInterviewReviewInput input, CancellationToken ct = default);
        /// <summary>The student's latest mentor recommendations, newest first (no comments).</summary>
        Task<List<InterviewMentorFeedbackDto>> GetRecommendationsAsync(InterviewStudent student, CancellationToken ct = default);
    }

    public class InterviewMentorService : IInterviewMentorService
    {
        public const int MaxCommentLength = 4000, MaxTopicLength = 120, MaxRecommendations = 5;

        private readonly ApplicationDbContext _db;
        private readonly IInterviewSessionService _sessions;
        private readonly Func<DateTime> _now;

        public InterviewMentorService(ApplicationDbContext db, IInterviewSessionService sessions) : this(db, sessions, () => DateTime.UtcNow) { }

        public InterviewMentorService(ApplicationDbContext db, IInterviewSessionService sessions, Func<DateTime> now)
        {
            _db = db;
            _sessions = sessions;
            _now = now;
        }

        public async Task<MentorSessionsPageDto> GetStudentSessionsAsync(InterviewMentor mentor, int studentId, int page, int pageSize, CancellationToken ct = default)
        {
            var history = await _sessions.GetHistoryAsync(studentId, mentor.OrganizationId, page, pageSize, ct);
            var ids = history.Items.Select(i => i.Id).ToList();
            var mine = await _db.InterviewMentorReviews.AsNoTracking()
                .Where(r => r.MentorId == mentor.MentorId && ids.Contains(r.InterviewSessionId))
                .Select(r => new { r.InterviewSessionId, r.IsReviewed, r.Comment, r.RecommendedMode })
                .ToListAsync(ct);
            return new MentorSessionsPageDto
            {
                Page = history.Page, PageSize = history.PageSize, Total = history.Total,
                Items = history.Items.Select(i =>
                {
                    var r = mine.FirstOrDefault(x => x.InterviewSessionId == i.Id);
                    return new MentorSessionSummaryDto
                    {
                        Id = i.Id, Mode = i.Mode, JobRole = i.JobRole, Difficulty = i.Difficulty, Technologies = i.Technologies,
                        Status = i.Status, StartedAt = i.StartedAt, CompletedAt = i.CompletedAt, OverallScore = i.OverallScore,
                        CompletionStatus = i.CompletionStatus, FollowUpLimit = i.FollowUpLimit, FollowUpsAsked = i.FollowUpsAsked, Progress = i.Progress,
                        ReviewedByMe = r?.IsReviewed == true,
                        HasMyComment = !string.IsNullOrEmpty(r?.Comment),
                        HasMyRecommendation = r?.RecommendedMode != null,
                    };
                }).ToList(),
            };
        }

        public async Task<MentorInterviewReviewDto> GetReviewAsync(InterviewMentor mentor, int sessionId, CancellationToken ct = default)
        {
            var review = await _db.InterviewMentorReviews.AsNoTracking()
                .Where(r => r.InterviewSessionId == sessionId && r.MentorId == mentor.MentorId && r.Session!.OrganizationId == mentor.OrganizationId)
                .FirstOrDefaultAsync(ct);
            var dto = review == null ? new MentorInterviewReviewDto { SessionId = sessionId } : ToDto(review);
            return await WithStudentAsync(dto, mentor, ct);
        }

        private async Task<MentorInterviewReviewDto> WithStudentAsync(MentorInterviewReviewDto dto, InterviewMentor mentor, CancellationToken ct)
        {
            var student = await _db.InterviewSessions.AsNoTracking()
                .Where(s => s.InterviewSessionId == dto.SessionId && s.OrganizationId == mentor.OrganizationId)
                .Join(_db.Students.AsNoTracking(), s => s.StudentId, st => st.StudentId, (s, st) => new { st.StudentId, st.FirstName, st.LastName })
                .FirstOrDefaultAsync(ct);
            if (student != null)
            {
                dto.StudentId = student.StudentId;
                dto.StudentName = $"{student.FirstName} {student.LastName}".Trim();
            }
            return dto;
        }

        public async Task<MentorInterviewReviewDto> SaveReviewAsync(InterviewMentor mentor, int sessionId, SaveMentorInterviewReviewInput input, CancellationToken ct = default)
        {
            if (input == null) throw new InterviewException(400, "VALIDATION_FAILED", "Send the review.");
            var errors = new Dictionary<string, string>();
            var comment = input.Comment?.Trim();
            if (string.IsNullOrEmpty(comment)) comment = null;
            else if (comment.Length > MaxCommentLength) errors["comment"] = $"Keep the comment under {MaxCommentLength} characters.";

            string? mode = null, difficulty = null, topic = input.RecommendedTopic?.Trim();
            if (string.IsNullOrEmpty(topic)) topic = null;
            if (!string.IsNullOrWhiteSpace(input.RecommendedMode))
            {
                mode = InterviewModes.All.FirstOrDefault(m => m.Equals(input.RecommendedMode.Trim(), StringComparison.OrdinalIgnoreCase));
                if (mode == null) errors["recommendedMode"] = "Choose Technical, HR, Coding or Project.";
            }
            if (!string.IsNullOrWhiteSpace(input.RecommendedDifficulty))
            {
                difficulty = InterviewDifficulties.All.FirstOrDefault(d => d.Equals(input.RecommendedDifficulty.Trim(), StringComparison.OrdinalIgnoreCase));
                if (difficulty == null) errors["recommendedDifficulty"] = "Choose Beginner, Intermediate or Advanced.";
            }
            if (topic is { Length: > MaxTopicLength }) errors["recommendedTopic"] = $"Use {MaxTopicLength} characters or fewer.";
            if (mode == null && !errors.ContainsKey("recommendedMode") && (difficulty != null || topic != null))
                errors["recommendedMode"] = "Choose the interview mode you recommend.";
            if (errors.Count > 0) throw new InterviewException(400, "VALIDATION_FAILED", "Please correct the highlighted fields.", errors);

            var status = await _db.InterviewSessions.AsNoTracking()
                .Where(s => s.InterviewSessionId == sessionId && s.OrganizationId == mentor.OrganizationId)
                .Select(s => s.Status).FirstOrDefaultAsync(ct)
                ?? throw new InterviewException(404, "SESSION_NOT_FOUND", "Interview not found.");
            if (status != InterviewSessionStatuses.Completed)
                throw new InterviewException(409, "SESSION_NOT_COMPLETED", "You can review an interview once the student has finished it.");

            var now = _now();
            var review = await _db.InterviewMentorReviews.FirstOrDefaultAsync(r => r.InterviewSessionId == sessionId && r.MentorId == mentor.MentorId, ct);
            if (review == null)
            {
                review = new InterviewMentorReview { InterviewSessionId = sessionId, MentorId = mentor.MentorId, CreatedAt = now };
                _db.InterviewMentorReviews.Add(review);
            }
            review.Comment = comment;
            review.IsReviewed = input.IsReviewed;
            review.RecommendedMode = mode;
            review.RecommendedDifficulty = mode == null ? null : difficulty;
            review.RecommendedTopic = mode == null ? null : topic;
            review.UpdatedAt = now;
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException?.Message.Contains("Duplicate", StringComparison.OrdinalIgnoreCase) == true)
            {
                throw new InterviewException(409, "CONCURRENT_UPDATE", "This review was saved at the same time somewhere else. Reload it and try again.");
            }
            return await WithStudentAsync(ToDto(review), mentor, ct);
        }

        public async Task<List<InterviewMentorFeedbackDto>> GetRecommendationsAsync(InterviewStudent student, CancellationToken ct = default) =>
            await Feedback(_db.InterviewMentorReviews.AsNoTracking()
                    .Where(r => r.Session!.StudentId == student.StudentId && r.Session.OrganizationId == student.OrganizationId && r.RecommendedMode != null))
                .OrderByDescending(f => f.UpdatedAt)
                .Take(MaxRecommendations)
                .ToListAsync(ct);

        /// <summary>The student-visible part of reviews (used by the report too). Never selects the comment.</summary>
        public static IQueryable<InterviewMentorFeedbackDto> Feedback(IQueryable<InterviewMentorReview> reviews) =>
            reviews.Select(r => new InterviewMentorFeedbackDto
            {
                SessionId = r.InterviewSessionId,
                MentorName = (r.Mentor!.FirstName + " " + r.Mentor.LastName).Trim(),
                IsReviewed = r.IsReviewed,
                RecommendedMode = r.RecommendedMode,
                RecommendedDifficulty = r.RecommendedDifficulty,
                RecommendedTopic = r.RecommendedTopic,
                UpdatedAt = r.UpdatedAt,
            });

        private static MentorInterviewReviewDto ToDto(InterviewMentorReview r) => new()
        {
            SessionId = r.InterviewSessionId, Comment = r.Comment, IsReviewed = r.IsReviewed,
            RecommendedMode = r.RecommendedMode, RecommendedDifficulty = r.RecommendedDifficulty, RecommendedTopic = r.RecommendedTopic,
            CreatedAt = r.CreatedAt, UpdatedAt = r.UpdatedAt,
        };
    }
}
