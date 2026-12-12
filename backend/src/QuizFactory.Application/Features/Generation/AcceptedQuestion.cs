using QuizFactory.Domain.Enums;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Принятый вопрос с исходной позицией и цитатой для последующих раундов
/// </summary>
public sealed record AcceptedQuestion(QuizKind Kind, int Slot, string Text, string EvidenceQuote);
