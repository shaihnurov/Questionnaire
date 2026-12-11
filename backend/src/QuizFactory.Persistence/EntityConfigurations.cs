using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain;

namespace QuizFactory.Persistence;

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

/// <summary>
/// Карта темы
/// </summary>
internal sealed class TopicConfiguration : IEntityTypeConfiguration<Topic>
{
    /// <summary>
    /// Настраивает поля темы и связь со снимками
    /// </summary>
    public void Configure(EntityTypeBuilder<Topic> entity)
    {
        Mapping.Aggregate(entity, "Topics");
        Mapping.JsonArray(entity.Property(item => item.ViewHistory));
        entity.HasMany(item => item.Snapshots).WithOne().HasForeignKey(item => item.TopicId);
        entity.Navigation(item => item.Snapshots).HasField("_snapshots").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Карта снимка источника
/// </summary>
internal sealed class SourceSnapshotConfiguration : IEntityTypeConfiguration<SourceSnapshot>
{
    /// <summary>
    /// Настраивает ключ в пределах темы и неизменяемые материалы
    /// </summary>
    public void Configure(EntityTypeBuilder<SourceSnapshot> entity)
    {
        entity.ToTable("SourceSnapshots");
        entity.HasKey(item => new { item.TopicId, item.Id });
        entity.Property(item => item.Id).ValueGeneratedNever();
        entity.Property(item => item.Url).HasConversion<string>();
        Mapping.JsonArray(entity.Property(item => item.Fragments));
        Mapping.JsonArray(entity.Property(item => item.Images));
    }
}

/// <summary>
/// Карта викторины и её вопросов
/// </summary>
internal sealed class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    /// <summary>
    /// Настраивает связь со снимком источника и закрытый пул вопросов
    /// </summary>
    public void Configure(EntityTypeBuilder<Quiz> entity)
    {
        Mapping.Aggregate(entity, "Quizzes");
        entity.HasOne<SourceSnapshot>().WithMany().HasForeignKey(item => new { item.TopicId, item.SourceSnapshotId }).OnDelete(DeleteBehavior.Restrict);
        entity.OwnsMany(item => item.Questions, questions =>
        {
            questions.ToTable("Questions");
            questions.WithOwner().HasForeignKey("QuizId");
            questions.HasKey("QuizId", nameof(Question.Id));
            questions.Property(item => item.Id).ValueGeneratedNever();
            questions.HasIndex("QuizId", nameof(Question.Position)).IsUnique();
            Mapping.Json(questions.Property(item => item.Content));
        });
        entity.Navigation(item => item.Questions).HasField("_questions").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Карта задания генерации
/// </summary>
internal sealed class GenerationJobConfiguration : IEntityTypeConfiguration<GenerationJob>
{
    /// <summary>
    /// Настраивает связи и уникальность незавершённого задания в теме
    /// </summary>
    public void Configure(EntityTypeBuilder<GenerationJob> entity)
    {
        Mapping.Aggregate(entity, "GenerationJobs");
        entity.HasOne<Topic>().WithMany().HasForeignKey(item => item.TopicId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<SourceSnapshot>().WithMany().HasForeignKey(item => new { item.TopicId, item.SourceSnapshotId }).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(item => item.TopicId).IsUnique().HasFilter("\"IsCompleted\" = FALSE");
    }
}

/// <summary>
/// Карта игровой попытки
/// </summary>
internal sealed class AttemptConfiguration : IEntityTypeConfiguration<Attempt>
{
    /// <summary>
    /// Настраивает снимок пула и результаты выдачи вопросов
    /// </summary>
    public void Configure(EntityTypeBuilder<Attempt> entity)
    {
        Mapping.Aggregate(entity, "Attempts");
        entity.HasOne<Quiz>().WithMany().HasForeignKey(item => item.QuizId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(item => item.PlayerId);
        entity.Ignore(item => item.IsCompleted);
        Mapping.JsonArray(entity.Property(item => item.Pool));
        entity.OwnsMany(item => item.Served, served =>
        {
            served.ToTable("ServedQuestions");
            served.WithOwner().HasForeignKey("AttemptId");
            served.HasKey("AttemptId", nameof(ServedQuestion.Position));
            served.Property(item => item.Position).ValueGeneratedNever();
            served.HasIndex("AttemptId", nameof(ServedQuestion.QuestionId)).IsUnique();
        });
        entity.Navigation(item => item.Served).HasField("_served").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Карта адаптации игрока
/// </summary>
internal sealed class PlayerAdaptationConfiguration : IEntityTypeConfiguration<PlayerAdaptation>
{
    /// <summary>
    /// Настраивает состояние игрока и журнал
    /// </summary>
    public void Configure(EntityTypeBuilder<PlayerAdaptation> entity)
    {
        Mapping.Aggregate(entity, "PlayerAdaptations");
        entity.OwnsMany(item => item.Events, events => Mapping.Events(events, "PlayerAdaptationEvents"));
        entity.Navigation(item => item.Events).HasField("_events").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Карта адаптации механик
/// </summary>
internal sealed class MechanicAdaptationConfiguration : IEntityTypeConfiguration<MechanicAdaptation>
{
    /// <summary>
    /// Настраивает общие веса механик и журнал
    /// </summary>
    public void Configure(EntityTypeBuilder<MechanicAdaptation> entity)
    {
        Mapping.Aggregate(entity, "MechanicAdaptations");
        entity.Property(item => item.MultipleChoiceWeight).HasPrecision(3, 1);
        entity.Property(item => item.TrueFalseWeight).HasPrecision(3, 1);
        entity.Property(item => item.ImageRevealWeight).HasPrecision(3, 1);
        entity.OwnsMany(item => item.Events, events => Mapping.Events(events, "MechanicAdaptationEvents"));
        entity.Navigation(item => item.Events).HasField("_events").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
