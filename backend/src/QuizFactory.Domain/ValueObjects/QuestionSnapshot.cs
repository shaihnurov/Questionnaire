using System.Collections.Immutable;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Содержимое вопроса на момент начала попытки
/// </summary>
public sealed record QuestionSnapshot(Guid QuestionId, string Text, Mechanic Mechanic, int Difficulty, ImmutableArray<AnswerOption> Options,
    string EvidenceQuote, SourceFragment Fragment, SourceImage? Image);
