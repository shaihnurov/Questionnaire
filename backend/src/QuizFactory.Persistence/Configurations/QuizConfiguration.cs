using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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

        entity.HasOne<GenerationJob>().WithMany().HasForeignKey(item => item.GenerationJobId).OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(item => new { item.GenerationJobId, item.Kind }).IsUnique();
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
