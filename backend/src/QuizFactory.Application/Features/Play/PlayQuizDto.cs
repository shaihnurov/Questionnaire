namespace QuizFactory.Application.Features.Play;

/// <summary>
/// Опубликованная викторина в каталоге
/// </summary>
public sealed record PlayQuizDto(Guid Id, string Kind, string TopicTitle, int QuestionCount);
