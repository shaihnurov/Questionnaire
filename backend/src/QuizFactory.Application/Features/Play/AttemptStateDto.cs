namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Текущее состояние игровой попытки
/// </summary>
public sealed record AttemptStateDto(Guid AttemptId, Guid QuizId, int Score, int CurrentStreak, int AnsweredCount, int QuestionCount,
    bool IsCompleted, PlayQuestionDto? CurrentQuestion);
