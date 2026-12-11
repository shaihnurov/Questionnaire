namespace QuizFactory.Domain.Enums;

/// <summary>
/// Этап выполнения генерации
/// </summary>
public enum GenerationStage 
{ 
    FetchingSources, 
    Generating, 
    Validating, 
    Saving 
}
