using System.Reflection;
using System.Text;
using System.Text.Json;
using Lingual.Modules.MezonBot.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Migrations;

[DbContext(typeof(MezonBotDbContext))]
[Migration("20261129180000_GrammarDeepGuides")]
public partial class GrammarDeepGuides : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(GrammarDeepGuidesSql.Build());

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep learning content in place so existing lesson progress remains valid.
    }
}

internal static class GrammarDeepGuidesSql
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string Build()
    {
        var assembly = typeof(GrammarDeepGuidesSql).Assembly;
        var resource = assembly.GetManifestResourceNames().SingleOrDefault(x =>
            x.EndsWith("Data.Grammar.tense-deep-guides.tsv", StringComparison.OrdinalIgnoreCase));
        if (resource is null)
            throw new InvalidOperationException("The detailed Grammar guide resource was not embedded.");

        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var sql = new StringBuilder();
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            var columns = line.Split('|');
            if (columns.Length != 7)
                throw new InvalidOperationException($"Invalid detailed Grammar guide row for {columns.ElementAtOrDefault(0)}.");

            var slug = columns[0].Trim();
            var examples = ParseRecords(columns[5], 4).Select(fields => new
            {
                englishSentence = fields[0],
                vietnameseTranslation = fields[1],
                grammarHighlight = fields[2],
                explanation = fields[3]
            }).ToArray();
            var questions = ParseRecords(columns[6], 5).Select((fields, index) => new
            {
                id = $"deep-{index + 1}",
                prompt = fields[0],
                correctKey = "A",
                explanation = $"Correct: {fields[1]}. Choose the form that matches the time reference and meaning in the sentence.",
                options = new[] { fields[1], fields[2], fields[3], fields[4] }
                    .Select((text, i) => new { key = ((char)('A' + i)).ToString(), text })
            }).ToArray();
            var formNotes = SplitArray(columns[2], "~~");
            var usageDetails = SplitArray(columns[3], "~~");
            var commonMistakes = SplitArray(columns[4], "~~");
            var theoryPatch = JsonSerializer.Serialize(new
            {
                decisionGuide = columns[1].Trim(),
                formNotes,
                usageDetails,
                commonMistakes,
                lessonChecklist = new[]
                {
                    "I can explain when this form is appropriate.",
                    "I can build affirmative, negative, and question forms.",
                    "I can explain why the example uses this form."
                }
            }, JsonOptions);
            var examplesJson = JsonSerializer.Serialize(examples, JsonOptions);
            var questionsJson = JsonSerializer.Serialize(questions, JsonOptions);

            sql.AppendLine($"UPDATE grammar_lessons SET theory_json = (jsonb_set(theory_json, '{{exercises}}', jsonb_build_array(theory_json->'exercises'->0) || {Q(questionsJson)}::jsonb) || {Q(theoryPatch)}::jsonb), examples_json = examples_json || {Q(examplesJson)}::jsonb, content_version = content_version + 1, updated_at = now() WHERE slug = {Q(slug)} AND NOT (theory_json ? 'decisionGuide');");
        }
        return sql.ToString();
    }

    private static string[] SplitArray(string value, string separator) =>
        value.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[][] ParseRecords(string value, int expectedFields) => value
        .Split('\u00A7', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(record => record.Split('~', StringSplitOptions.TrimEntries))
        .Select(fields => fields.Length == expectedFields
            ? fields
            : throw new InvalidOperationException("Invalid detailed Grammar content record."))
        .ToArray();

    private static string Q(string value) => "'" + value.Replace("'", "''") + "'";
}

