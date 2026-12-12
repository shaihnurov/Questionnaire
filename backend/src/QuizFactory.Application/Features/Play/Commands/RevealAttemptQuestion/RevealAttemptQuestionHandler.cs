using MediatR;

namespace QuizFactory.Application.Features.Play.Commands.RevealAttemptQuestion;

/// <summary>
/// Раскрывает часть изображения
/// </summary>
internal sealed class RevealAttemptQuestionHandler(PlayService play) : IRequestHandler<RevealAttemptQuestionCommand, AttemptStateDto>
{
    /// <inheritdoc/>
    public Task<AttemptStateDto> Handle(RevealAttemptQuestionCommand request, CancellationToken token) =>
        play.RevealAsync(request.AttemptId, request.PlayerId, request.QuestionId, request.ExpectedRevealCount, token);
}
