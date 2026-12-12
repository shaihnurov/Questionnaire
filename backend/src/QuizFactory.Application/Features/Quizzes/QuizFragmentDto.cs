namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Исходный нумерованный фрагмент статьи
/// </summary>
public sealed record QuizFragmentDto(Guid Id, int Number, string Text);
