using Lingual.Modules.MezonBot.Domain;
using Lingual.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Configurations;

public sealed class GrammarLessonConfiguration : BaseConfiguration<GrammarLesson>
{
    public override void Configure(EntityTypeBuilder<GrammarLesson> builder)
    {
        base.Configure(builder);
        builder.ToTable("grammar_lessons");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.Title).HasMaxLength(160).IsRequired();
        builder.Property(x => x.TitleVi).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(180).IsRequired();
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.Property(x => x.Description).HasMaxLength(800).IsRequired();
        builder.Property(x => x.CefrLevel).HasMaxLength(2).IsRequired();
        builder.Property(x => x.EstimatedMinutes).HasDefaultValue((short)10).IsRequired();
        builder.Property(x => x.DisplayOrder).IsRequired();
        builder.Property(x => x.TheoryJson).HasColumnType("jsonb").HasDefaultValue("{}").IsRequired();
        builder.Property(x => x.ExamplesJson).HasColumnType("jsonb").HasDefaultValue("[]").IsRequired();
        builder.Property(x => x.IsPublished).HasDefaultValue(true).IsRequired();
        builder.Property(x => x.ContentVersion).HasDefaultValue(1).IsRequired();
        builder.HasOne(x => x.Topic).WithMany(x => x.Lessons).HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Quiz).WithOne().HasForeignKey<GrammarLesson>(x => x.QuizId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => new { x.TopicId, x.CefrLevel, x.DisplayOrder });
    }
}
