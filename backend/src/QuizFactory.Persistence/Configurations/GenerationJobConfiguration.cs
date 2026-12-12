using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;
using QuizFactory.Domain.Enums;

namespace QuizFactory.Persistence.Configurations;

/// <summary>
/// Карта задания генерации
/// </summary>
internal sealed class GenerationJobConfiguration : IEntityTypeConfiguration<GenerationJob>
{
    /// <summary>
    /// Настраивает связи и уникальность активного задания в теме
    /// </summary>
    public void Configure(EntityTypeBuilder<GenerationJob> entity)
    {
        Mapping.Aggregate(entity, "GenerationJobs");
        entity.Property(item => item.CompletedQuizzes).HasDefaultValue(0);
        Mapping.JsonArray(entity.Property(item => item.FailedQuizzes).HasDefaultValueSql("'[]'::jsonb"));
        entity.Property(item => item.QueuedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        entity.HasOne<Topic>().WithMany().HasForeignKey(item => item.TopicId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(item => item.TopicId).IsUnique().HasFilter($"\"State\" IN ({(int)GenerationState.Pending}, {(int)GenerationState.Running})");
    }
}
