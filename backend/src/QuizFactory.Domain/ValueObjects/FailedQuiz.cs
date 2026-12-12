using System.Collections.Immutable;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Причины, по которым тип квиза не был сохранён
/// </summary>
public sealed record FailedQuiz(QuizKind Kind, ImmutableArray<QuizFailureReason> Reasons);
