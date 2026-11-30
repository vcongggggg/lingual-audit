using Lingual.SharedKernel.Entities;

namespace Lingual.Modules.MezonBot.Domain;

public sealed class GrammarTopic : EntityBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ParentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameVi { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public short DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public GrammarTopic? Parent { get; set; }
    public ICollection<GrammarTopic> Children { get; set; } = new List<GrammarTopic>();
    public ICollection<GrammarLesson> Lessons { get; set; } = new List<GrammarLesson>();
}
