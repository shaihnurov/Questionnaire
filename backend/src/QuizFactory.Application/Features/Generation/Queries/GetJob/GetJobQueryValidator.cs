using FluentValidation;

namespace QuizFactory.Application.Features.Generation.Queries.GetJob;

/// <summary>
/// Проверка идентификатора
/// </summary>
internal sealed class GetJobQueryValidator : AbstractValidator<GetJobQuery>
{
    /// <summary>
    /// Требует непустой идентификатор
    /// </summary>
    public GetJobQueryValidator() => RuleFor(request => request.Id).NotEmpty().WithMessage("An ID is required.");
}
