using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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
        entity.OwnsMany(item => item.Events, events =>
        {
            events.ToTable("PlayerAdaptationEvents");
            events.WithOwner().HasForeignKey("StateId");
            events.HasKey("StateId", nameof(AdaptationEvent.Id));
            events.Property(item => item.Id).ValueGeneratedNever();
            events.Property(item => item.OldValue).HasPrecision(3, 1);
            events.Property(item => item.NewValue).HasPrecision(3, 1);
            events.HasOne<Attempt>().WithMany().HasForeignKey(item => item.AttemptId).OnDelete(DeleteBehavior.Restrict);
            events.HasIndex("StateId", nameof(AdaptationEvent.AttemptId));
        });
        entity.Navigation(item => item.Events).HasField("_events").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
