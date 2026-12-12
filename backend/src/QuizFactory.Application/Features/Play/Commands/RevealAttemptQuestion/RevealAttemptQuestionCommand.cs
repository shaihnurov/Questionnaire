using MediatR;

namespace QuizFactory.Application.Features.Play.Commands.RevealAttemptQuestion;

/// <summary>
/// Раскрывает часть изображения
/// </summary>
public sealed record RevealAttemptQuestionCommand(Guid AttemptId, Guid PlayerId, Guid QuestionId, int ExpectedRevealCount) : IRequest<AttemptStateDto>;
