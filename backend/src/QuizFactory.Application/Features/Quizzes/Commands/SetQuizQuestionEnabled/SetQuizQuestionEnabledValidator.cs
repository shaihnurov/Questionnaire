using FluentValidation;

namespace QuizFactory.Application.Features.Quizzes.Commands.SetQuizQuestionEnabled;

/// <summary>
/// Проверяет версию для изменения доступности вопроса
/// </summary>
internal sealed class SetQuizQuestionEnabledValidator : AbstractValidator<SetQuizQuestionEnabledCommand>
{
    /// <summary>
    /// Регистрирует проверку версии
    /// </summary>
    public SetQuizQuestionEnabledValidator() => RuleFor(command => command.Version).GreaterThanOrEqualTo(0);
}
