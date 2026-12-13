using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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

        entity.HasIndex(item => item.WikipediaPageId).IsUnique();
        entity.Property(item => item.SourceUrl).HasConversion<string>();
        entity.HasMany(item => item.Snapshots).WithOne().HasForeignKey(item => item.TopicId);
        entity.Navigation(item => item.Snapshots).HasField("_snapshots").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}