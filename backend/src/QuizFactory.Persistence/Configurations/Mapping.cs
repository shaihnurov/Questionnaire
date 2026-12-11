using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

/// <summary>
/// Общие параметры ключей, версий и значений JSON
/// </summary>
internal static class Mapping
{
    /// <summary>
    /// Настраивает идентификатор и токен конкурентности агрегата
    /// </summary>
    public static void Aggregate<T>(EntityTypeBuilder<T> entity, string table) where T : AggregateRoot
    {
        entity.ToTable(table);
        entity.HasKey(item => item.Id);
        entity.Property(item => item.Id).ValueGeneratedNever();
        entity.Property(item => item.Version).IsConcurrencyToken();
    }

    /// <summary>
    /// Хранит типизированное значение домена в jsonb
    /// </summary>
    public static void Json<T>(PropertyBuilder<T> property)
    {
        property.HasColumnType("jsonb").HasConversion(
            value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
            value => JsonSerializer.Deserialize<T>(value, (JsonSerializerOptions?)null)!);
    }

    /// <summary>
    /// Хранит неизменяемую коллекцию и отслеживает замену её значения
    /// </summary>
    public static void JsonArray<T>(PropertyBuilder<ImmutableArray<T>> property)
    {
        Json(property);
        property.Metadata.SetValueComparer(new ValueComparer<ImmutableArray<T>>(
            (left, right) => left.Equals(right), value => value.GetHashCode(), value => value));
    }

    /// <summary>
    /// Настраивает отдельную таблицу журнала для одного состояния
    /// </summary>
    public static void Events<T>(OwnedNavigationBuilder<T, AdaptationEvent> events, string table) where T : AggregateRoot
    {
        events.ToTable(table);
        events.WithOwner().HasForeignKey("StateId");
        events.HasKey("StateId", nameof(AdaptationEvent.Id));
        events.Property(item => item.Id).ValueGeneratedNever();
        events.Property(item => item.OldValue).HasPrecision(3, 1);
        events.Property(item => item.NewValue).HasPrecision(3, 1);
        events.HasIndex("StateId", nameof(AdaptationEvent.SourceType), nameof(AdaptationEvent.SourceId));
    }
}
