using MediatR;

namespace QuizFactory.Application.Features.Play.Commands.AnswerAttemptQuestion;

/// <summary>
/// Принимает ответ на игровой вопрос
/// </summary>
internal sealed class AnswerAttemptQuestionHandler(PlayService play) : IRequestHandler<AnswerAttemptQuestionCommand, AnswerResponseDto>
{
    /// <inheritdoc/>
    public Task<AnswerResponseDto> Handle(AnswerAttemptQuestionCommand request, CancellationToken token) =>
        play.AnswerAsync(request.AttemptId, request.PlayerId, request.QuestionId, request.OptionIndex, token);
}
