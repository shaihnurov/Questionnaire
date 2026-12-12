using System.Text.Json.Serialization;

namespace QuizFactory.Api.Controllers;

/// <summary>
/// Версия викторины, которую видел редактор
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record QuizVersionRequest([property: JsonRequired] long Version);
