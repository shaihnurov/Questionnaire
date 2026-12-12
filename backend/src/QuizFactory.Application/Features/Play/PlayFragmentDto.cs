namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Фрагмент источника из снимка попытки
/// </summary>
public sealed record PlayFragmentDto(Guid Id, int Number, string Text);
