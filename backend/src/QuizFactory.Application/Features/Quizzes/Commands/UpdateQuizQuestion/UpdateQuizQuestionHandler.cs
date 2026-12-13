using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Quizzes.Commands.UpdateQuizQuestion;

/// <summary>
/// Сохраняет правку текста и вариантов на основе исходного вопроса
/// </summary>
internal sealed class UpdateQuizQuestionHandler(QuizEditor editor, IQuizRepository quizzes) : IRequestHandler<UpdateQuizQuestionCommand, QuizMutationDto>
{
    /// <inheritdoc/>
    public async Task<QuizMutationDto> Handle(UpdateQuizQuestionCommand request, CancellationToken cancellationToken)
    {
        var quiz = await editor.LoadAsync(request.Id, request.Version, cancellationToken);
        var question = QuizEditor.GetQuestion(quiz, request.QuestionId);

        var source = await quizzes.GetSourceSnapshotAsync(quiz.TopicId, quiz.SourceSnapshotId, cancellationToken)
            ?? throw new InvalidOperationException("The original quiz snapshot is missing.");

        var content = question.Content with
        {
            Text = request.Text,
            Options = [.. request.Options.Select(option => new AnswerOption(option.Text, option.IsCorrect))]
        };

        try
        {
            quiz.EditQuestion(request.QuestionId, source, content);
        }
        catch (ArgumentException error)
        {
            throw new QuizEditorException(400, "invalid_question", error.Message);
        }

        return await editor.SaveAsync(quiz, cancellationToken);
    }
}