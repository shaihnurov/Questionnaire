using MediatR;

namespace QuizFactory.Application.Features.Quizzes.Commands.MarkQuizReady;

/// <summary>
/// Проверяет готовность викторины и сохраняет новый статус
/// </summary>
internal sealed class MarkQuizReadyHandler(QuizEditor editor) : IRequestHandler<MarkQuizReadyCommand, QuizMutationDto>
{
    /// <inheritdoc/>
    public async Task<QuizMutationDto> Handle(MarkQuizReadyCommand request, CancellationToken cancellationToken)
    {
        var quiz = await editor.LoadAsync(request.Id, request.Version, cancellationToken);
        quiz.MarkReady();
        return await editor.SaveAsync(quiz, cancellationToken);
    }
}
