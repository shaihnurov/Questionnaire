using FluentValidation;

namespace QuizFactory.Application.Features.Quizzes.Commands.UpdateQuizQuestion;

/// <summary>
/// Проверяет входные значения перед обращением к хранилищу
/// </summary>
internal sealed class UpdateQuizQuestionValidator : AbstractValidator<UpdateQuizQuestionCommand>
{
    /// <summary>
    /// Регистрирует проверки версии, текста и вариантов
    /// </summary>
    public UpdateQuizQuestionValidator()
    {
        RuleFor(command => command.Version).GreaterThanOrEqualTo(0);
        RuleFor(command => command.Text).NotEmpty();
        RuleFor(command => command.Options).NotEmpty();
        RuleForEach(command => command.Options).NotNull();
    }
}
