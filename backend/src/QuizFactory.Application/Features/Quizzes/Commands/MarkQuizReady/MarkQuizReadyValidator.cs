using FluentValidation;

namespace QuizFactory.Application.Features.Quizzes.Commands.MarkQuizReady;

/// <summary>
/// Проверяет версию для перехода к публикации
/// </summary>
internal sealed class MarkQuizReadyValidator : AbstractValidator<MarkQuizReadyCommand>
{
    /// <summary>
    /// Регистрирует проверку версии
    /// </summary>
    public MarkQuizReadyValidator() => RuleFor(command => command.Version).GreaterThanOrEqualTo(0);
}
