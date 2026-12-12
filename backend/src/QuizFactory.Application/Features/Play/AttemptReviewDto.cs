namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Ответ на один вопрос завершённой попытки
/// </summary>
public sealed record AttemptReviewDto(Guid QuestionId, int Position, string Text, PlayOptionDto ChosenOption, PlayOptionDto CorrectOption, bool IsCorrect,
    int Points, int TargetDifficulty, int ServedDifficulty, string EvidenceQuote, Uri SourceUrl, PlayImageAttributionDto? ImageAttribution);
