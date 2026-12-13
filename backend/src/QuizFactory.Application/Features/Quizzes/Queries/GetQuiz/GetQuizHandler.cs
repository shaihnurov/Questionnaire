using MediatR;
using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;

namespace QuizFactory.Application.Features.Quizzes.Queries.GetQuiz;

/// <summary>
/// Загружает представление викторины с исходными материалами
/// </summary>
internal sealed class GetQuizHandler(IQuizRepository quizzes) : IRequestHandler<GetQuizQuery, QuizDetailsDto>
{
    /// <inheritdoc/>
    public async Task<QuizDetailsDto> Handle(GetQuizQuery request, CancellationToken cancellationToken) =>
        await quizzes.ReadEditorQuizAsync(request.Id, cancellationToken) ?? throw new QuizEditorException(404, "quiz_not_found", "Quiz not found.");
}