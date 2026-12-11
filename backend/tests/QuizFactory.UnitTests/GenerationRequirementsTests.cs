using QuizFactory.Domain.ValueObjects;
using QuizFactory.Tests.Domain;

namespace QuizFactory.UnitTests;

/// <summary>
/// Проверяет пограничные значения и причины отказа
/// </summary>
public sealed class GenerationRequirementsTests
{
    /// <summary>
    /// Учитывает настроенные пороги включительно
    /// </summary>
    [Fact]
    public void ChecksBothLimits()
    {
        var (_, snapshot) = DomainFixture.CreateTopic();
        var length = snapshot.Fragments.Single().Text.Length;
        var requirements = new GenerationRequirements(1, length);
        Assert.Null(requirements.GetIneligibilityReason(snapshot));
        Assert.Equal("Нет снимка темы.", requirements.GetIneligibilityReason(null));
        Assert.Equal("Недостаточно свободных изображений: 1 из 4.", new GenerationRequirements(4, length).GetIneligibilityReason(snapshot));
        Assert.Equal($"Недостаточно текста: {length} из 8000 символов.", new GenerationRequirements(1).GetIneligibilityReason(snapshot));
    }
}
