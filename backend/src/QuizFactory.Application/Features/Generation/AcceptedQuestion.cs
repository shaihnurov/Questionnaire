using QuizFactory.Domain.Enums;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Текст принятого вопроса с исходной позицией для поиска дублей
/// </summary>
public sealed record AcceptedQuestion(QuizKind Kind, int Slot, Mechanic Mechanic, string Text);
