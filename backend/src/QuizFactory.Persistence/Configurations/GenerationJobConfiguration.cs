using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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
