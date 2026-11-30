using Lingual.SharedKernel.Entities;

namespace Lingual.Modules.MezonBot.Domain;

public sealed class GrammarLesson : EntityBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TopicId { get; set; }
    public Guid? QuizId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string TitleVi { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CefrLevel { get; set; } = "A1";
    public short EstimatedMinutes { get; set; } = 10;
    public short DisplayOrder { get; set; }
    public string TheoryJson { get; set; } = "{}";
    public string ExamplesJson { get; set; } = "[]";
    public bool IsPublished { get; set; } = true;
    public int ContentVersion { get; set; } = 1;
    public GrammarTopic? Topic { get; set; }
    public Quiz? Quiz { get; set; }
    public ICollection<GrammarLessonProgress> Progress { get; set; } = new List<GrammarLessonProgress>();
}
