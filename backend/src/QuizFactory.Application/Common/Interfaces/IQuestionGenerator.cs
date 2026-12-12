using QuizFactory.Application.Features.Generation;

namespace QuizFactory.Application.Common.Interfaces;

/// <summary>
/// Клиент генерации вопросов
/// </summary>
public interface IQuestionGenerator
{
    /// <summary>
    /// Получает исходный ответ модели
    /// </summary>
    Task<ModelResponse> GenerateAsync(QuestionRequest request, CancellationToken cancellationToken);
}
