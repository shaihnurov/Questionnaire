using QuizFactory.Domain.Entities;

namespace QuizFactory.Domain.ValueObjects;

/// <summary>
/// Минимальный объём материалов для генерации викторин
/// </summary>
public sealed record GenerationRequirements(int MinImages = 4, int MinTextLength = 8000)
{
    /// <summary>
    /// Возвращает причины недоступности генерации или null для готового снимка
    /// </summary>
    public string? GetIneligibilityReason(SourceSnapshot? snapshot)
    {
        if (snapshot is null)
            return "No topic snapshot available.";

        var reasons = new List<string>();
        var imageCount = snapshot.GetUsableImages().Count();
        var required = Math.Max(4, MinImages);
        if (imageCount < required)
            reasons.Add($"Not enough freely licensed images: {imageCount} of {required}.");
        var length = snapshot.Fragments.Sum(fragment => fragment.Text.Length);
        if (length < MinTextLength)
            reasons.Add($"Not enough text: {length} of {MinTextLength} characters.");
        return reasons.Count == 0 ? null : string.Join(" ", reasons);
    }
}
