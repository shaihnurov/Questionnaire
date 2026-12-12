namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Индекс и текст варианта ответа
/// </summary>
public sealed record PlayOptionDto(int OptionIndex, string Text);
