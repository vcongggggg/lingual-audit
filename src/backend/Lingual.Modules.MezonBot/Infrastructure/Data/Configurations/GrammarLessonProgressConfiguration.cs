using Lingual.Modules.MezonBot.Domain;
using Lingual.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Configurations;

public sealed class GrammarLessonProgressConfiguration : BaseConfiguration<GrammarLessonProgress>
{
    public override void Configure(EntityTypeBuilder<GrammarLessonProgress> builder)
    {
        base.Configure(builder);
        builder.ToTable("grammar_lesson_progress");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.LessonId).IsRequired();
        builder.Property(x => x.IsCompleted).HasDefaultValue(false).IsRequired();
        builder.Property(x => x.BestAccuracy).HasPrecision(5, 2).HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.TotalAttempts).HasDefaultValue(0).IsRequired();
        builder.HasOne(x => x.Lesson).WithMany(x => x.Progress).HasForeignKey(x => x.LessonId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.UserId, x.LessonId }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.LastStudiedAt });
    }
}
