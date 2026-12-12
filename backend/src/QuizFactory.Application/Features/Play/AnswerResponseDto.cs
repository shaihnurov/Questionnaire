namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Разбор принятого ответа и состояние после его сохранения
/// </summary>
public sealed record AnswerResponseDto(AnswerFeedbackDto Feedback, AttemptStateDto State);
