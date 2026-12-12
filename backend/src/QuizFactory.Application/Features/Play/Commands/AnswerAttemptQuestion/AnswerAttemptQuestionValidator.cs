using FluentValidation;

namespace QuizFactory.Application.Features.Play.Commands.AnswerAttemptQuestion;

/// <summary>
/// Проверяет параметры игрового запроса
/// </summary>
internal sealed class AnswerAttemptQuestionValidator : AbstractValidator<AnswerAttemptQuestionCommand>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public AnswerAttemptQuestionValidator()
    {
        RuleFor(request => request.PlayerId).NotEmpty();
        RuleFor(request => request.AttemptId).NotEmpty();
        RuleFor(request => request.QuestionId).NotEmpty();
        RuleFor(request => request.OptionIndex).GreaterThanOrEqualTo(0);
    }
}
