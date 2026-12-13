using QuizFactory.Domain.Enums;
using System.Collections.Immutable;

namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Содержимое вопроса, проверяемое по снимку источника
/// </summary>
public sealed record QuestionContent(string Text, Mechanic Mechanic, int Difficulty, Guid FragmentId, string EvidenceQuote,
    ImmutableArray<AnswerOption> Options, Guid? ImageId = null);
