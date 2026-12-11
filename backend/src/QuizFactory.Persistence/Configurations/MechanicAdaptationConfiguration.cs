using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuizFactory.Domain.Entities;

namespace QuizFactory.Persistence.Configurations;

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
