namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Нумерованный фрагмент статьи
/// </summary>
public sealed record SourceFragment(Guid Id, int Number, string Text);
