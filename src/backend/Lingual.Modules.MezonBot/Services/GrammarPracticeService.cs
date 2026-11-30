using System.Text.Json;
using System.Text.Json.Nodes;
using Lingual.Modules.MezonBot.Domain;
using Lingual.Modules.MezonBot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Lingual.Modules.MezonBot.Services;

public sealed class GrammarPracticeService(MezonBotDbContext db)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<GrammarTopicDto>> GetCatalogAsync(string? level, CancellationToken ct)
    {
        var topics = await db.GrammarTopics.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name).ToListAsync(ct);
        var lessonsQuery = db.GrammarLessons.AsNoTracking().Where(x => x.IsPublished);
        if (!string.IsNullOrWhiteSpace(level)) lessonsQuery = lessonsQuery.Where(x => x.CefrLevel == level.Trim().ToUpperInvariant());
        var lessons = await lessonsQuery.OrderBy(x => x.DisplayOrder).ThenBy(x => x.Title).ToListAsync(ct);
        return topics.Select(topic => new GrammarTopicDto(topic.Id, topic.ParentId, topic.Name, topic.NameVi,
            topic.Slug, topic.Description, lessons.Where(x => x.TopicId == topic.Id)
                .Select(x => new GrammarLessonSummaryDto(x.Id, x.Title, x.TitleVi, x.Slug, x.Description,
                    x.CefrLevel, x.EstimatedMinutes, CountExercises(x.TheoryJson))).ToList())).ToList();
    }

    public async Task<GrammarLessonDto?> GetLessonAsync(string slug, CancellationToken ct)
    {
        var lesson = await db.GrammarLessons.AsNoTracking().Include(x => x.Topic)
            .FirstOrDefaultAsync(x => x.Slug == slug && x.IsPublished && x.Topic != null && x.Topic.IsActive, ct);
        if (lesson is null) return null;
        var theory = JsonNode.Parse(lesson.TheoryJson) as JsonObject ?? new JsonObject();
        var quizzes = ReadExercises(theory).Select(x => new GrammarExerciseDto(x.Id, x.Prompt, x.Options, x.Explanation)).ToList();
        if (theory["exercises"] is JsonArray exerciseArray)
            foreach (var item in exerciseArray.OfType<JsonObject>()) item.Remove("correctKey");
        return new GrammarLessonDto(lesson.Id, lesson.TopicId, lesson.Topic!.Name, lesson.Topic.NameVi,
            lesson.Title, lesson.TitleVi, lesson.Slug, lesson.Description, lesson.CefrLevel,
            lesson.EstimatedMinutes, JsonSerializer.SerializeToElement(theory, JsonOptions),
            JsonDocument.Parse(lesson.ExamplesJson).RootElement.Clone(), quizzes, lesson.QuizId);
    }

    public async Task<GrammarAnswerDto?> CheckAnswerAsync(string slug, string questionId, string answer, CancellationToken ct)
    {
        var json = await db.GrammarLessons.AsNoTracking().Where(x => x.Slug == slug && x.IsPublished)
            .Select(x => x.TheoryJson).FirstOrDefaultAsync(ct);
        if (json is null) return null;
        var root = JsonNode.Parse(json) as JsonObject;
        var exercise = ReadExercises(root).FirstOrDefault(x => x.Id == questionId);
        if (exercise is null) return null;
        var isCorrect = string.Equals(answer.Trim(), exercise.CorrectKey, StringComparison.OrdinalIgnoreCase);
        var correctText = exercise.Options.FirstOrDefault(x => x.Key == exercise.CorrectKey)?.Text ?? exercise.CorrectKey;
        return new GrammarAnswerDto(questionId, isCorrect, correctText, exercise.Explanation);
    }

    private static int CountExercises(string json)
    {
        try { return (JsonNode.Parse(json)?["exercises"] as JsonArray)?.Count ?? 0; }
        catch (JsonException) { return 0; }
    }

    private static List<GrammarExerciseData> ReadExercises(JsonObject? root)
    {
        if (root?["exercises"] is not JsonArray exercises) return [];
        return exercises.OfType<JsonObject>().Select(x => new GrammarExerciseData(
            x["id"]?.GetValue<string>() ?? string.Empty,
            x["prompt"]?.GetValue<string>() ?? string.Empty,
            (x["options"] as JsonArray ?? []).OfType<JsonObject>().Select(o => new GrammarOptionDto(
                o["key"]?.GetValue<string>() ?? string.Empty, o["text"]?.GetValue<string>() ?? string.Empty)).ToList(),
            JsonSerializer.SerializeToElement(x["explanation"], JsonOptions),
            x["correctKey"]?.GetValue<string>() ?? string.Empty)).ToList();
    }
}

public sealed record GrammarTopicDto(Guid Id, Guid? ParentId, string Name, string NameVi, string Slug, string? Description, IReadOnlyList<GrammarLessonSummaryDto> Lessons);
public sealed record GrammarLessonSummaryDto(Guid Id, string Title, string TitleVi, string Slug, string Description, string CefrLevel, short EstimatedMinutes, int QuestionCount);
public sealed record GrammarLessonDto(Guid Id, Guid TopicId, string TopicName, string TopicNameVi, string Title, string TitleVi, string Slug, string Description, string CefrLevel, short EstimatedMinutes, JsonElement Theory, JsonElement Examples, IReadOnlyList<GrammarExerciseDto> Exercises, Guid? QuizId);
public sealed record GrammarExerciseDto(string Id, string Prompt, IReadOnlyList<GrammarOptionDto> Options, JsonElement Explanation);
public sealed record GrammarOptionDto(string Key, string Text);
public sealed record GrammarAnswerDto(string QuestionId, bool IsCorrect, string CorrectAnswer, JsonElement Explanation);
public sealed record GrammarAnswerRequest(string QuestionId, string Answer);
internal sealed record GrammarExerciseData(string Id, string Prompt, IReadOnlyList<GrammarOptionDto> Options, JsonElement Explanation, string CorrectKey);
