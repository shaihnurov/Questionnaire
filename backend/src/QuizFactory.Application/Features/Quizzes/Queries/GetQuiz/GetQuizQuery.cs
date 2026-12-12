using MediatR;

namespace QuizFactory.Application.Features.Quizzes.Queries.GetQuiz;

/// <summary>
/// Запрашивает викторину для редактора
/// </summary>
public sealed record GetQuizQuery(Guid Id) : IRequest<QuizDetailsDto>;
