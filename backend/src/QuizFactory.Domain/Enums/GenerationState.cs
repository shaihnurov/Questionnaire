namespace QuizFactory.Domain.Enums;

/// <summary>
/// Состояние задания генерации
/// </summary>
public enum GenerationState 
{ 
    Pending, 
    Running, 
    Failed, 
    Completed 
}
