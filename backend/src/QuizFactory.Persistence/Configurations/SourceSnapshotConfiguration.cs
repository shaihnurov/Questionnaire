using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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
