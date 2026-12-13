using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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
        entity.Property<bool>("AdaptationProcessed");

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