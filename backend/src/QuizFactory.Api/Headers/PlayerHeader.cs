using QuizFactory.Application.Exceptions;
using QuizFactory.Application.Features.Play;

namespace QuizFactory.Api.Headers;

/// <summary>
/// Заголовок с идентификатором анонимного игрока
/// </summary>
internal static class PlayerHeader
{
    /// <summary>
    /// Имя заголовка игрового API
    /// </summary>
    public const string Name = "X-Player-Id";

    /// <summary>
    /// Проверяет формат идентификатора на границе API
    /// </summary>
    public static Guid Parse(string? value) => Guid.TryParse(value, out var playerId) && playerId != Guid.Empty
        ? playerId : throw new PlayException(400, "invalid_player_id", "X-Player-Id must contain a non-empty GUID.");
}
