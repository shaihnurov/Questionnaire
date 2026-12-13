using MediatR;

namespace QuizFactory.Application.Features.Quizzes.Commands.SetQuizQuestionEnabled;

/// <summary>
/// Меняет доступность вопроса в пуле викторины
/// </summary>
internal sealed class SetQuizQuestionEnabledHandler(QuizEditor editor) : IRequestHandler<SetQuizQuestionEnabledCommand, QuizMutationDto>
{
    /// <inheritdoc/>
    public async Task<QuizMutationDto> Handle(SetQuizQuestionEnabledCommand request, CancellationToken cancellationToken)
    {
        var quiz = await editor.LoadAsync(request.Id, request.Version, cancellationToken);

        QuizEditor.GetQuestion(quiz, request.QuestionId);
        quiz.SetQuestionEnabled(request.QuestionId, request.IsEnabled);

        return await editor.SaveAsync(quiz, cancellationToken);
    }
}