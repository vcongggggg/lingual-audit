using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Lingual.Modules.MezonBot.Domain;
using Lingual.Modules.MezonBot.Infrastructure.Data;
using Lingual.Modules.MezonBot.Infrastructure.Data.Migrations;
using Lingual.Modules.MezonBot.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Lingual.Modules.MezonBot.Tests;

public class GrammarPracticeServiceTests
{
    private static MezonBotDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<MezonBotDbContext>()
            .UseInMemoryDatabase($"Grammar_Test_{Guid.NewGuid()}")
            .Options;
        return new MezonBotDbContext(options);
    }

    private static (GrammarTopic Topic, GrammarLesson LessonA1, GrammarLesson LessonB1) SeedSampleGrammar(MezonBotDbContext db)
    {
        var topic = new GrammarTopic
        {
            Id = Guid.NewGuid(),
            Name = "English Tenses",
            NameVi = "Các thì tiếng Anh",
            Slug = "tenses",
            Description = "All core tenses",
            DisplayOrder = 1,
            IsActive = true
        };

        var lessonA1 = new GrammarLesson
        {
            Id = Guid.NewGuid(),
            TopicId = topic.Id,
            Title = "Present Simple",
            TitleVi = "Thì hiện tại đơn",
            Slug = "present-simple",
            Description = "Daily habits and facts.",
            CefrLevel = "A1",
            EstimatedMinutes = 10,
            DisplayOrder = 1,
            IsPublished = true,
            ExamplesJson = "[{\"englishSentence\":\"Lan walks to school.\",\"vietnameseTranslation\":\"Lan đi bộ tới trường.\",\"grammarHighlight\":\"walks\",\"explanation\":{\"en\":\"Habit\",\"vi\":\"Thói quen\"}}]",
            TheoryJson = """
            {
              "definition": { "en": "Used for habits.", "vi": "Dùng cho thói quen." },
              "exercises": [
                {
                  "id": "complete-1",
                  "prompt": "Lan _____ to school every day.",
                  "correctKey": "C",
                  "explanation": { "en": "SecretExplanationMarker: walks is third person singular.", "vi": "Ngôi thứ 3 số ít thêm s." },
                  "options": [
                    { "key": "A", "text": "walk" },
                    { "key": "B", "text": "walking" },
                    { "key": "C", "text": "walks" },
                    { "key": "D", "text": "is walk" }
                  ]
                }
              ]
            }
            """
        };

        var lessonB1 = new GrammarLesson
        {
            Id = Guid.NewGuid(),
            TopicId = topic.Id,
            Title = "Present Perfect",
            TitleVi = "Thì hiện tại hoàn thành",
            Slug = "present-perfect",
            Description = "Past action with present relevance.",
            CefrLevel = "B1",
            EstimatedMinutes = 12,
            DisplayOrder = 2,
            IsPublished = true,
            ExamplesJson = "[]",
            TheoryJson = """{ "exercises": [] }"""
        };

        var hiddenLesson = new GrammarLesson
        {
            Id = Guid.NewGuid(),
            TopicId = topic.Id,
            Title = "Unpublished Draft",
            TitleVi = "Nháp",
            Slug = "draft-lesson",
            Description = "Draft",
            CefrLevel = "A1",
            EstimatedMinutes = 5,
            DisplayOrder = 3,
            IsPublished = false,
            ExamplesJson = "[]",
            TheoryJson = "{}"
        };

        db.GrammarTopics.Add(topic);
        db.GrammarLessons.AddRange(lessonA1, lessonB1, hiddenLesson);
        db.SaveChanges();
        return (topic, lessonA1, lessonB1);
    }

    [Fact]
    public async Task GetCatalogAsync_ReturnsActiveTopicsAndFiltersByCefrLevel()
    {
        using var db = CreateDb();
        SeedSampleGrammar(db);
        var service = new GrammarPracticeService(db);

        var allCatalog = await service.GetCatalogAsync(null, CancellationToken.None);
        allCatalog.Should().HaveCount(1);
        allCatalog[0].Lessons.Should().HaveCount(2);
        allCatalog[0].Lessons[0].QuestionCount.Should().Be(1);
        allCatalog[0].Lessons[1].QuestionCount.Should().Be(0);

        var a1Catalog = await service.GetCatalogAsync("a1", CancellationToken.None);
        a1Catalog.Should().HaveCount(1);
        a1Catalog[0].Lessons.Should().ContainSingle(l => l.Slug == "present-simple");
    }

    [Fact]
    public async Task GetLessonAsync_StripsExercisesFromTheoryAndNeverLeaksAnswers()
    {
        using var db = CreateDb();
        SeedSampleGrammar(db);
        var service = new GrammarPracticeService(db);

        var dto = await service.GetLessonAsync("present-simple", CancellationToken.None);
        dto.Should().NotBeNull();
        dto!.Exercises.Should().HaveCount(1);
        dto.Exercises[0].Options.Should().HaveCount(4);

        dto.Theory.TryGetProperty("exercises", out _).Should().BeFalse();

        var wireJson = JsonSerializer.Serialize(dto);
        wireJson.Should().NotContain("correctKey");
        wireJson.Should().NotContain("SecretExplanationMarker");
        wireJson.Should().NotContain("Ngôi thứ 3 số ít thêm s");
    }

    [Fact]
    public async Task CheckAnswerAsync_GradesCorrectAndWrongAnswersAndReturnsCorrectKey()
    {
        using var db = CreateDb();
        SeedSampleGrammar(db);
        var service = new GrammarPracticeService(db);

        var right = await service.CheckAnswerAsync("present-simple", "complete-1", "c", CancellationToken.None);
        right.Should().NotBeNull();
        right!.IsCorrect.Should().BeTrue();
        right.CorrectKey.Should().Be("C");
        right.CorrectAnswer.Should().Be("walks");
        right.Explanation.GetProperty("en").GetString().Should().Contain("SecretExplanationMarker");

        var wrong = await service.CheckAnswerAsync("present-simple", "complete-1", "A", CancellationToken.None);
        wrong.Should().NotBeNull();
        wrong!.IsCorrect.Should().BeFalse();
        wrong.CorrectKey.Should().Be("C");
        wrong.CorrectAnswer.Should().Be("walks");

        (await service.CheckAnswerAsync("missing-slug", "complete-1", "C", CancellationToken.None)).Should().BeNull();
        (await service.CheckAnswerAsync("present-simple", "missing-q", "C", CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public void CompleteGrammarCurriculumSql_ShufflesOptionsAcrossAllFourKeys()
    {
        var sql = CompleteGrammarCurriculumSql.Build();
        var matches = Regex.Matches(sql, @"\\?""correctKey\\?""\s*:\s*\\?""([ABCD])\\?""");
        matches.Count.Should().Be(530);

        var counts = new Dictionary<string, int> { ["A"] = 0, ["B"] = 0, ["C"] = 0, ["D"] = 0 };
        foreach (Match m in matches)
        {
            counts[m.Groups[1].Value]++;
        }

        counts["A"].Should().BeGreaterThanOrEqualTo(80);
        counts["B"].Should().BeGreaterThanOrEqualTo(80);
        counts["C"].Should().BeGreaterThanOrEqualTo(80);
        counts["D"].Should().BeGreaterThanOrEqualTo(80);
    }
}
