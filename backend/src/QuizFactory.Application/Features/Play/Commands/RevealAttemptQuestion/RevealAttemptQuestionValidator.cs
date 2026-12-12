using FluentValidation;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Features.Play.Commands.RevealAttemptQuestion;

/// <summary>
/// Проверяет параметры игрового запроса
/// </summary>
internal sealed class RevealAttemptQuestionValidator : AbstractValidator<RevealAttemptQuestionCommand>
{
    /// <summary>
    /// Настраивает проверку запроса
    /// </summary>
    public RevealAttemptQuestionValidator()
    {
        RuleFor(request => request.PlayerId).NotEmpty();
        RuleFor(request => request.AttemptId).NotEmpty();
        RuleFor(request => request.QuestionId).NotEmpty();
        RuleFor(request => request.ExpectedRevealCount).InclusiveBetween(0, Attempt.RevealLimit);
    }
}
