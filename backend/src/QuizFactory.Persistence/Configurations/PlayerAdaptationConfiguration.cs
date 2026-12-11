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
        entity.OwnsMany(item => item.Events, events => Mapping.Events(events, "PlayerAdaptationEvents"));
        entity.Navigation(item => item.Events).HasField("_events").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
