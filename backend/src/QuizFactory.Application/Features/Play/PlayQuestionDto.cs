namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Поля вопроса, доступные до ответа
/// </summary>
public sealed record PlayQuestionDto(Guid QuestionId, int Position, string Text, string Mechanic, int TargetDifficulty, int ServedDifficulty,
    IReadOnlyList<string> Options, int RevealCount, Uri? ImageUrl, string? ImageAlt);
