using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Несохранённый тип квиза с причинами отказа
/// </summary>
public sealed record FailedQuizDto(string Kind, QuizFailureReason[] Reasons);
