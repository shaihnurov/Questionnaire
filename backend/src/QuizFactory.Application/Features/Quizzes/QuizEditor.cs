using QuizFactory.Application.Common.Interfaces.Repositories;
using QuizFactory.Application.Exceptions;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Проверяет версию и фиксирует команды редактора
/// </summary>
internal sealed class QuizEditor(IQuizRepository quizzes)
{
    /// <summary>
    /// Загружает викторину и проверяет версию, которую видел редактор
    /// </summary>
    public async Task<Quiz> LoadAsync(Guid id, long version, CancellationToken token)
    {
        var quiz = await quizzes.GetAsync(id, token) ?? throw new QuizEditorException(404, "quiz_not_found", "Quiz not found.");
        if (quiz.Version != version)
            throw VersionConflict();

        return quiz;
    }

    /// <summary>
    /// Находит вопрос только в пределах указанной викторины
    /// </summary>
    public static Question GetQuestion(Quiz quiz, Guid id) =>
        quiz.Questions.SingleOrDefault(question => question.Id == id)
        ?? throw new QuizEditorException(404, "question_not_found", "Question not found in this quiz.");

    /// <summary>
    /// Атомарно сохраняет команду и преобразует конфликт при записи
    /// </summary>
    public async Task<QuizMutationDto> SaveAsync(Quiz quiz, CancellationToken token)
    {
        if (!await quizzes.SaveEditorChangesAsync(token))
            throw VersionConflict();

        return new QuizMutationDto(quiz.Id, quiz.Status.ToString(), quiz.Version);
    }

    /// <summary>
    /// Сообщает клиенту о необходимости загрузить новую версию
    /// </summary>
    private static QuizEditorException VersionConflict() =>
        new(409, "quiz_version_conflict", "This quiz changed since you opened it. Reload it to get the latest version.");
}
