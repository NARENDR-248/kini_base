using TalentSphereAPI.DTOs.AI;
using TalentSphereAPI.Models;

public interface IAssessmentAiService
{
    Task<Assessment> GenerateQuestionsAsync(GenerateAssessmentDto dto);

    /// <summary>
    /// Question drafts for a person to review. Nothing is saved: no assessment or question rows are created.
    /// Only questions with exactly four options and exactly one correct option are returned.
    /// </summary>
    Task<AssessmentQuestionDraftResult> DraftQuestionsAsync(AssessmentQuestionDraftRequest request, CancellationToken ct = default);
}

public sealed record AssessmentQuestionDraftRequest(string Topic, string Difficulty, int Count, string Model, TimeSpan Timeout);

public sealed record AssessmentQuestionDraftResult(bool Success, List<AiGeneratedQuestionDto> Questions, string? Error, string? Model, int? PromptTokens, int? CompletionTokens, decimal? CostUsd);