using QuizFactory.Domain.ValueObjects;

namespace QuizFactory.Application.Features.Generation;

/// <summary>
/// Изображение и подобранный сервером контекст
/// </summary>
public sealed record ImageContext(int Number, SourceImage Image, Guid FragmentId, string FragmentExcerpt);
