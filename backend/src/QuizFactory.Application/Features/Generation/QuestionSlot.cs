namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Назначение вопроса на сервере
/// </summary>
public sealed record QuestionSlot(int Slot, string Mechanic, int Difficulty, int? ImageNumber, bool? StatementIsTrue, int? AssignedFragmentNumber);
