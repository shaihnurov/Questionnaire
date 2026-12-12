namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Разбор только что принятого ответа
/// </summary>
public sealed record AnswerFeedbackDto(PlayQuestionDto Question, bool IsCorrect, PlayOptionDto ChosenOption, PlayOptionDto CorrectOption, int Points,
    string EvidenceQuote, PlayFragmentDto Fragment, Uri SourceUrl, PlayImageAttributionDto? ImageAttribution);
