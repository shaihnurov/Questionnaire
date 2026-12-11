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
            return "Нет снимка темы.";

        var reasons = new List<string>();
        var imageCount = snapshot.GetUsableImages().Count();
        if (imageCount < MinImages)
            reasons.Add($"Недостаточно свободных изображений: {imageCount} из {MinImages}.");
        var length = snapshot.Fragments.Sum(fragment => fragment.Text.Length);
        if (length < MinTextLength)
            reasons.Add($"Недостаточно текста: {length} из {MinTextLength} символов.");
        return reasons.Count == 0 ? null : string.Join(" ", reasons);
    }
}
