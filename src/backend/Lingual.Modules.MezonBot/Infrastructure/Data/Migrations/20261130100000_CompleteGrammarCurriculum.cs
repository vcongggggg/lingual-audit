using System.Reflection;
using System.Text;
using System.Text.Json;
using Lingual.Modules.MezonBot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Migrations;

[DbContext(typeof(MezonBotDbContext))]
[Migration("20261130100000_CompleteGrammarCurriculum")]
public partial class CompleteGrammarCurriculum : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql(CompleteGrammarCurriculumSql.Build());

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep authored learning content in place so lesson progress remains valid.
    }
}

internal static class CompleteGrammarCurriculumSql
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Build()
    {
        var assembly = typeof(CompleteGrammarCurriculumSql).Assembly;
        var resource = assembly.GetManifestResourceNames().SingleOrDefault(x =>
            x.EndsWith("Data.Grammar.comprehensive-lessons.json", StringComparison.OrdinalIgnoreCase));
        if (resource is null)
            throw new InvalidOperationException("The comprehensive Grammar content resource was not embedded.");

        using var stream = assembly.GetManifestResourceStream(resource)!;
        var lessons = JsonSerializer.Deserialize<List<LessonContent>>(stream, JsonOptions)
            ?? throw new InvalidOperationException("The comprehensive Grammar content resource is empty.");
        Validate(lessons);

        var sql = new StringBuilder();
        foreach (var lesson in lessons)
        {
            var examples = lesson.Examples.Select(example => new
            {
                englishSentence = example.Sentence,
                vietnameseTranslation = example.Translation,
                grammarHighlight = example.Focus,
                explanation = example.Explanation
            });
            var exercises = lesson.Exercises.Select((exercise, index) => new
            {
                id = $"complete-{index + 1}",
                prompt = exercise.Prompt,
                correctKey = ((char)('A' + Array.IndexOf(exercise.Options, exercise.Answer))).ToString(),
                explanation = exercise.Explanation,
                options = exercise.Options.Select((text, optionIndex) => new
                {
                    key = ((char)('A' + optionIndex)).ToString(),
                    text
                })
            });
            var theoryPatch = JsonSerializer.Serialize(new
            {
                decisionGuide = lesson.DecisionGuide,
                definition = lesson.DecisionGuide,
                formulaNotes = lesson.FormulaNotes,
                usage = lesson.UsageDetails,
                usageDetails = lesson.UsageDetails,
                commonMistakes = lesson.CommonMistakes,
                exercises
            }, JsonOptions);
            var examplesJson = JsonSerializer.Serialize(examples, JsonOptions);

            sql.AppendLine($"UPDATE grammar_lessons SET theory_json = theory_json || {Q(theoryPatch)}::jsonb, examples_json = {Q(examplesJson)}::jsonb, content_version = content_version + 1, updated_at = now() WHERE slug = {Q(lesson.Slug)} AND is_published;");
        }

        var slugs = string.Join(",", lessons.Select(x => Q(x.Slug)));
        sql.AppendLine($"""
            DO $grammar_content$
            DECLARE
                expected_count integer := {lessons.Count};
                matched_count integer;
                published_count integer;
            BEGIN
                SELECT COUNT(*) INTO matched_count FROM grammar_lessons WHERE is_published AND slug IN ({slugs});
                SELECT COUNT(*) INTO published_count FROM grammar_lessons WHERE is_published;
                IF matched_count <> expected_count OR published_count <> expected_count THEN
                    RAISE EXCEPTION 'Comprehensive Grammar content covers % lessons, matched % of % published lessons.', expected_count, matched_count, published_count;
                END IF;
            END $grammar_content$;
            """);
        return sql.ToString();
    }

    private static void Validate(IReadOnlyCollection<LessonContent> lessons)
    {
        if (lessons.Count == 0 || lessons.Any(x => x is null) ||
            lessons.Select(x => x.Slug).Distinct(StringComparer.Ordinal).Count() != lessons.Count)
            throw new InvalidOperationException("Comprehensive Grammar content must have unique lesson slugs.");

        foreach (var lesson in lessons)
        {
            if (string.IsNullOrWhiteSpace(lesson.Slug) ||
                !IsValid(lesson.DecisionGuide) ||
                !IsValid(lesson.FormulaNotes) ||
                lesson.UsageDetails is null ||
                lesson.UsageDetails.Length == 0 ||
                lesson.UsageDetails.Any(x => !IsValid(x)) ||
                lesson.CommonMistakes is null ||
                lesson.CommonMistakes.Length == 0 ||
                lesson.CommonMistakes.Any(x => !IsValid(x)) ||
                lesson.Examples is null ||
                lesson.Examples.Length != 3 ||
                lesson.Exercises is null ||
                lesson.Exercises.Length != 5 ||
                lesson.Examples.Any(x => x is null ||
                    string.IsNullOrWhiteSpace(x.Sentence) ||
                    string.IsNullOrWhiteSpace(x.Translation) ||
                    string.IsNullOrWhiteSpace(x.Focus) ||
                    !IsValid(x.Explanation)))
                throw new InvalidOperationException($"Incomplete comprehensive Grammar content for {lesson.Slug}.");

            foreach (var exercise in lesson.Exercises)
            {
                if (exercise is null ||
                    string.IsNullOrWhiteSpace(exercise.Prompt) ||
                    !IsValid(exercise.Explanation) ||
                    exercise.Options is null ||
                    exercise.Options.Length != 4 ||
                    exercise.Options.Any(string.IsNullOrWhiteSpace) ||
                    exercise.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != 4 ||
                    string.IsNullOrWhiteSpace(exercise.Answer) ||
                    exercise.Options.Count(x => string.Equals(x, exercise.Answer, StringComparison.Ordinal)) != 1)
                    throw new InvalidOperationException($"Invalid answer options for Grammar exercise in {lesson.Slug}.");
            }
        }
    }

    private static bool IsValid(LocalizedText value) =>
        value is not null &&
        !string.IsNullOrWhiteSpace(value.En) &&
        !string.IsNullOrWhiteSpace(value.Vi);

    private static bool IsValid(LocalizedList value) =>
        value is not null &&
        value.En is { Length: > 0 } &&
        value.Vi is { Length: > 0 } &&
        value.En.All(x => !string.IsNullOrWhiteSpace(x)) &&
        value.Vi.All(x => !string.IsNullOrWhiteSpace(x));

    private static string Q(string value) => "'" + value.Replace("'", "''") + "'";

    private sealed record LessonContent(
        string Slug,
        LocalizedText DecisionGuide,
        LocalizedList FormulaNotes,
        LocalizedText[] UsageDetails,
        LocalizedText[] CommonMistakes,
        ExampleContent[] Examples,
        ExerciseContent[] Exercises);

    private sealed record LocalizedText(string En, string Vi);
    private sealed record LocalizedList(string[] En, string[] Vi);
    private sealed record ExampleContent(string Sentence, string Translation, string Focus, LocalizedText Explanation);
    private sealed record ExerciseContent(string Prompt, string[] Options, string Answer, LocalizedText Explanation);
}
