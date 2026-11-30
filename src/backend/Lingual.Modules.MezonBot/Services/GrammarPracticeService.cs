using System.Text.Json;
using System.Text.Json.Nodes;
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
        if (!string.IsNullOrWhiteSpace(level))
        {
            var normalizedLevel = level.Trim().ToUpperInvariant();
            lessonsQuery = lessonsQuery.Where(x => x.CefrLevel == normalizedLevel);
        }

        // Project summary columns only so large TheoryJson/ExamplesJson blobs (~900 KB) stay on PostgreSQL.
        var lessons = await lessonsQuery
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Title)
            .Select(x => new
            {
                x.Id,
                x.TopicId,
                x.Title,
                x.TitleVi,
                x.Slug,
                x.Description,
                x.CefrLevel,
                x.EstimatedMinutes
            })
            .ToListAsync(ct);

        Dictionary<Guid, int> exerciseCounts;
        if (db.Database.IsRelational())
        {
            exerciseCounts = await db.Database
                .SqlQueryRaw<GrammarExerciseCountRow>(
                    "SELECT id AS \"Id\", COALESCE(jsonb_array_length(theory_json->'exercises'), 0) AS \"Count\" FROM grammar_lessons WHERE is_published")
                .ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        }
        else
        {
            var rawTheories = await db.GrammarLessons.AsNoTracking()
                .Where(x => x.IsPublished)
                .Select(x => new { x.Id, x.TheoryJson })
                .ToListAsync(ct);
            exerciseCounts = rawTheories.ToDictionary(x => x.Id, x => CountExercises(x.TheoryJson));
        }

        var lessonsByTopic = lessons.ToLookup(x => x.TopicId);
        return topics.Select(topic => new GrammarTopicDto(
            topic.Id,
            topic.ParentId,
            topic.Name,
            topic.NameVi,
            topic.Slug,
            topic.Description,
            lessonsByTopic[topic.Id]
                .Select(x => new GrammarLessonSummaryDto(
                    x.Id,
                    x.Title,
                    x.TitleVi,
                    x.Slug,
                    x.Description,
                    x.CefrLevel,
                    x.EstimatedMinutes,
                    exerciseCounts.GetValueOrDefault(x.Id)))
                .ToList())).ToList();
    }

    public async Task<GrammarLessonDto?> GetLessonAsync(string slug, CancellationToken ct)
    {
        var lesson = await db.GrammarLessons.AsNoTracking().Include(x => x.Topic)
            .FirstOrDefaultAsync(x => x.Slug == slug && x.IsPublished && x.Topic != null && x.Topic.IsActive, ct);
        if (lesson is null) return null;

        var theory = JsonNode.Parse(lesson.TheoryJson) as JsonObject ?? new JsonObject();
        var quizzes = ReadExercises(theory)
            .Select(x => new GrammarExerciseDto(x.Id, x.Prompt, x.Options))
            .ToList();

        // Strip exercises from Theory so neither correctKey nor answer-revealing explanations are duplicated/leaked.
        theory.Remove("exercises");

        using var examplesDoc = JsonDocument.Parse(lesson.ExamplesJson);
        return new GrammarLessonDto(
            lesson.Id,
            lesson.TopicId,
            lesson.Topic!.Name,
            lesson.Topic.NameVi,
            lesson.Title,
            lesson.TitleVi,
            lesson.Slug,
            lesson.Description,
            lesson.CefrLevel,
            lesson.EstimatedMinutes,
            JsonSerializer.SerializeToElement(theory, JsonOptions),
            examplesDoc.RootElement.Clone(),
            quizzes,
            lesson.QuizId);
    }

    public async Task<GrammarAnswerDto?> CheckAnswerAsync(string slug, string questionId, string answer, CancellationToken ct)
    {
        var json = await db.GrammarLessons.AsNoTracking()
            .Where(x => x.Slug == slug && x.IsPublished)
            .Select(x => x.TheoryJson)
            .FirstOrDefaultAsync(ct);
        if (json is null) return null;

        var root = JsonNode.Parse(json) as JsonObject;
        var exercise = ReadExercises(root).FirstOrDefault(x => x.Id == questionId);
        if (exercise is null) return null;

        var isCorrect = string.Equals(answer.Trim(), exercise.CorrectKey, StringComparison.OrdinalIgnoreCase);
        var correctText = exercise.Options
            .FirstOrDefault(x => string.Equals(x.Key, exercise.CorrectKey, StringComparison.OrdinalIgnoreCase))?.Text
            ?? exercise.CorrectKey;
        return new GrammarAnswerDto(questionId, isCorrect, exercise.CorrectKey, correctText, exercise.Explanation);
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

    private sealed record GrammarExerciseCountRow(Guid Id, int Count);
}

public sealed record GrammarTopicDto(Guid Id, Guid? ParentId, string Name, string NameVi, string Slug, string? Description, IReadOnlyList<GrammarLessonSummaryDto> Lessons);
public sealed record GrammarLessonSummaryDto(Guid Id, string Title, string TitleVi, string Slug, string Description, string CefrLevel, short EstimatedMinutes, int QuestionCount);
public sealed record GrammarLessonDto(Guid Id, Guid TopicId, string TopicName, string TopicNameVi, string Title, string TitleVi, string Slug, string Description, string CefrLevel, short EstimatedMinutes, JsonElement Theory, JsonElement Examples, IReadOnlyList<GrammarExerciseDto> Exercises, Guid? QuizId);
public sealed record GrammarExerciseDto(string Id, string Prompt, IReadOnlyList<GrammarOptionDto> Options);
public sealed record GrammarOptionDto(string Key, string Text);
public sealed record GrammarAnswerDto(string QuestionId, bool IsCorrect, string CorrectKey, string CorrectAnswer, JsonElement Explanation);
public sealed record GrammarAnswerRequest(string QuestionId, string Answer);
internal sealed record GrammarExerciseData(string Id, string Prompt, IReadOnlyList<GrammarOptionDto> Options, JsonElement Explanation, string CorrectKey);
