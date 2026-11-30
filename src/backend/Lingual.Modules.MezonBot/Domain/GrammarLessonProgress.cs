using Lingual.SharedKernel.Entities;

namespace Lingual.Modules.MezonBot.Domain;

public sealed class GrammarLessonProgress : EntityBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid LessonId { get; set; }
    public bool IsCompleted { get; set; }
    public decimal BestAccuracy { get; set; }
    public int TotalAttempts { get; set; }
    public DateTime? LastStudiedAt { get; set; }
    public GrammarLesson? Lesson { get; set; }
}
