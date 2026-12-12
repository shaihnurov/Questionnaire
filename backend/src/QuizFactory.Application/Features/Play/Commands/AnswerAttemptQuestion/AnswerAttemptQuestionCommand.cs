using MediatR;

namespace QuizFactory.Application.Features.Play.Commands.AnswerAttemptQuestion;

/// <summary>
/// Принимает ответ на игровой вопрос
/// </summary>
public sealed record AnswerAttemptQuestionCommand(Guid AttemptId, Guid PlayerId, Guid QuestionId, int OptionIndex) : IRequest<AnswerResponseDto>;
