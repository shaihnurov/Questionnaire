namespace QuizFactory.Application.Features.Quizzes;

/// <summary>
/// Редактируемый вопрос с исходными доказательствами
/// </summary>
public sealed record QuizQuestionDto(Guid Id, string Text, IReadOnlyList<AnswerOptionDto> Options, int Difficulty, string Mechanic,
    bool IsEnabled, QuizFragmentDto Fragment, string EvidenceQuote, QuizImageDto? Image);
