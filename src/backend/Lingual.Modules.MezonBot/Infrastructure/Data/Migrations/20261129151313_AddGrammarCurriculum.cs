using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Lingual.Modules.MezonBot.Infrastructure.Data.Migrations;

public partial class AddGrammarCurriculum : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS grammar_topics (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(), parent_id uuid NULL REFERENCES grammar_topics(id) ON DELETE RESTRICT,
                name varchar(120) NOT NULL, name_vi varchar(160) NOT NULL, slug varchar(140) NOT NULL UNIQUE,
                description varchar(500), display_order smallint NOT NULL DEFAULT 0, is_active boolean NOT NULL DEFAULT true,
                created_at timestamptz NOT NULL DEFAULT now(), updated_at timestamptz NULL);
            CREATE TABLE IF NOT EXISTS grammar_lessons (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(), topic_id uuid NOT NULL REFERENCES grammar_topics(id) ON DELETE RESTRICT,
                quiz_id uuid NULL REFERENCES quizzes(id) ON DELETE SET NULL, title varchar(160) NOT NULL,
                title_vi varchar(200) NOT NULL, slug varchar(180) NOT NULL UNIQUE, description varchar(800) NOT NULL,
                cefr_level varchar(2) NOT NULL, estimated_minutes smallint NOT NULL DEFAULT 10, display_order smallint NOT NULL,
                theory_json jsonb NOT NULL DEFAULT '{}'::jsonb, examples_json jsonb NOT NULL DEFAULT '[]'::jsonb,
                is_published boolean NOT NULL DEFAULT true, content_version integer NOT NULL DEFAULT 1,
                created_at timestamptz NOT NULL DEFAULT now(), updated_at timestamptz NULL);
            CREATE TABLE IF NOT EXISTS grammar_lesson_progress (
                id uuid PRIMARY KEY DEFAULT gen_random_uuid(), user_id uuid NOT NULL,
                lesson_id uuid NOT NULL REFERENCES grammar_lessons(id) ON DELETE CASCADE,
                is_completed boolean NOT NULL DEFAULT false, best_accuracy numeric(5,2) NOT NULL DEFAULT 0,
                total_attempts integer NOT NULL DEFAULT 0, last_studied_at timestamptz NULL,
                created_at timestamptz NOT NULL DEFAULT now(), updated_at timestamptz NULL);
            CREATE UNIQUE INDEX IF NOT EXISTS ix_grammar_topics_slug ON grammar_topics(slug);
            CREATE INDEX IF NOT EXISTS ix_grammar_topics_parent_id_display_order ON grammar_topics(parent_id, display_order);
            CREATE UNIQUE INDEX IF NOT EXISTS ix_grammar_lessons_slug ON grammar_lessons(slug);
            CREATE UNIQUE INDEX IF NOT EXISTS ix_grammar_lessons_quiz_id ON grammar_lessons(quiz_id);
            CREATE INDEX IF NOT EXISTS ix_grammar_lessons_topic_id_cefr_level_display_order ON grammar_lessons(topic_id, cefr_level, display_order);
            CREATE UNIQUE INDEX IF NOT EXISTS ix_grammar_lesson_progress_user_id_lesson_id ON grammar_lesson_progress(user_id, lesson_id);
            CREATE INDEX IF NOT EXISTS ix_grammar_lesson_progress_user_id_last_studied_at ON grammar_lesson_progress(user_id, last_studied_at);
            """);
        migrationBuilder.Sql(GrammarCurriculumSql.Build());
        migrationBuilder.Sql(CompleteGrammarCurriculumSql.Build());
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Keep curriculum records so learner history and progress remain valid when rolling back app code.
    }
}

#nullable enable
internal static class GrammarCurriculumSql
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Dictionary<string, (string En, string Vi, string Highlight, string Why)> ExtraTenseExamples = new(StringComparer.Ordinal)
    {
        ["present-simple"] = ("Water boils at 100°C.", "Nước sôi ở 100°C.", "boils", "The present simple describes a general fact."),
        ["present-continuous"] = ("I am working from home today.", "Hôm nay tôi đang làm việc tại nhà.", "am working", "Today describes a temporary situation."),
        ["present-perfect"] = ("They have already eaten lunch.", "Họ đã ăn trưa rồi.", "have eaten", "Already marks a completed action with present relevance."),
        ["present-perfect-continuous"] = ("It has been raining since dawn.", "Trời đã mưa từ lúc bình minh.", "has been raining", "Since dawn marks duration up to now."),
        ["past-simple"] = ("He bought a bicycle yesterday.", "Hôm qua anh ấy đã mua một chiếc xe đạp.", "bought", "Yesterday is a finished past time."),
        ["past-continuous"] = ("We were walking when we met Hoa.", "Chúng tôi đang đi bộ thì gặp Hoa.", "were walking / met", "The walk is background; meeting is the shorter event."),
        ["past-perfect"] = ("She had locked the door before leaving.", "Cô ấy đã khóa cửa trước khi rời đi.", "had locked", "Locking happened before leaving."),
        ["past-perfect-continuous"] = ("They had been travelling all night.", "Họ đã đi suốt đêm.", "had been travelling", "The continuous form emphasizes duration."),
        ["future-simple"] = ("I will help you with those bags.", "Tôi sẽ giúp bạn mang những chiếc túi đó.", "will help", "Will can make an offer."),
        ["be-going-to"] = ("He is going to study engineering.", "Anh ấy dự định học ngành kỹ thuật.", "is going to study", "Going to describes a prior intention."),
        ["future-continuous"] = ("We will be waiting outside the theatre.", "Chúng tôi sẽ đang đợi bên ngoài nhà hát.", "will be waiting", "The action will be in progress at a future time."),
        ["future-perfect"] = ("By noon, they will have reached the coast.", "Đến trưa, họ sẽ tới bờ biển.", "will have reached", "By noon marks a completion deadline."),
        ["future-perfect-continuous"] = ("By July, he will have been teaching for a year.", "Đến tháng Bảy, anh ấy sẽ dạy được một năm.", "will have been teaching", "For a year measures duration up to a future point.")
    };
    private static readonly Dictionary<string, (string Prompt, string Answer, string Wrong1, string Wrong2, string Wrong3)> WordFormQuizzes = new(StringComparer.Ordinal)
    {
        ["word-form-nouns"] = ("Her _____ surprised everyone. (DECIDE)", "decision", "decisive", "decided", "decisively"),
        ["word-form-verbs"] = ("The plan _____ if everyone contributes. (SUCCESS)", "will succeed", "successful", "successfully", "success"),
        ["word-form-adjectives"] = ("It is _____ to cross here at night. (DANGER)", "dangerous", "danger", "dangerously", "endanger"),
        ["word-form-adverbs"] = ("Please drive _____. (CARE)", "carefully", "careful", "care", "caring"),
        ["word-formation"] = ("The company plans to _____ 20 graduates. (EMPLOY)", "employ", "employment", "employer", "employable"),
        ["prefixes"] = ("Please _____ the instructions. (READ)", "reread", "reader", "reading", "readable"),
        ["suffixes"] = ("The instructions were very _____. (HELP)", "helpful", "help", "helpfully", "helplessly"),
        ["common-word-form-patterns"] = ("She gave a _____ explanation. (CLEAR)", "clear", "clearly", "clearance", "clarify"),
        ["advanced-word-formation"] = ("The committee reached a _____ decision. (CONSIDER)", "considered", "considerately", "consideration", "consider")
    };
    private static readonly (string Slug, string? Parent, string Name, string Vi, string Description)[] Topics =
    [
        ("tenses", null, "English Tenses", "Các thì tiếng Anh", "Learn forms, meanings and time reference across English tenses."),
        ("present-tenses", "tenses", "Present Tenses", "Các thì hiện tại", "Habits, events in progress, experience and duration."),
        ("past-tenses", "tenses", "Past Tenses", "Các thì quá khứ", "Finished events, background actions and earlier past events."),
        ("future-tenses", "tenses", "Future Tenses", "Các thì tương lai", "Predictions, intentions, arrangements and future duration."),
        ("tense-comparisons", "tenses", "Tense Comparisons", "Phân biệt các thì", "Choose tense by comparing time, completion and meaning."),
        ("comparisons", null, "Comparisons", "Các dạng so sánh", "Compare equality, difference, degree and change."),
        ("comparison-core", "comparisons", "Core Comparison Forms", "Cấu trúc so sánh cơ bản", "Compare two things and identify an extreme."),
        ("comparison-equality", "comparisons", "Equality and Difference", "Ngang bằng và kém hơn", "Express equal, lower or changing degree."),
        ("comparison-patterns", "comparisons", "Advanced Comparison Patterns", "Mẫu so sánh nâng cao", "Use paired patterns and irregular forms."),
        ("passive", null, "Passive Voice", "Câu bị động", "Focus on the receiver and preserve tense when changing voice."),
        ("passive-basics", "passive", "Foundations", "Cấu trúc cơ bản", "Build passive clauses and choose whether the agent matters."),
        ("passive-tenses", "passive", "Passive by Tense", "Bị động theo thì", "Keep tense on be and use the past participle."),
        ("passive-advanced", "passive", "Advanced Passive Patterns", "Bị động nâng cao", "Handle modals, future forms, two objects and reporting verbs."),
        ("passive-transformations", "passive", "Voice Transformations", "Chuyển đổi chủ động và bị động", "Preserve tense, object roles, agent and meaning."),
        ("conditionals", null, "Conditional Sentences", "Câu điều kiện", "Express facts, likely outcomes and unreal situations."),
        ("conditional-types", "conditionals", "Conditional Types", "Các loại câu điều kiện", "Compare time and likelihood across conditional forms."),
        ("conditional-expressions", "conditionals", "Conditional Linkers", "Liên từ điều kiện", "Use unless, provided that and as long as."),
        ("conditional-advanced", "conditionals", "Advanced Conditionals", "Câu điều kiện nâng cao", "Use formal inversion and avoid tense mismatches."),
        ("word-forms", null, "Word Forms", "Từ loại và cấu tạo từ", "Choose and build word forms from sentence context."),
        ("word-parts", "word-forms", "Parts of Speech", "Các từ loại", "Recognize the grammatical role required by a sentence."),
        ("word-building", "word-forms", "Word Building", "Cấu tạo từ", "Use prefixes and suffixes to change meaning and word class."),
        ("word-patterns", "word-forms", "Word Form Patterns", "Mẫu từ loại thường gặp", "Use common derivational patterns and context clues."),
        ("other-grammar", null, "Other Grammar Topics", "Các chủ điểm ngữ pháp khác", "Browse essential grammar by category."),
        ("determiners", "other-grammar", "Determiners", "Từ hạn định", "Articles and quantifiers specify nouns and amounts."),
        ("prepositions", "other-grammar", "Prepositions", "Giới từ", "Express time, place, movement and word partnerships."),
        ("pronouns", "other-grammar", "Pronouns", "Đại từ", "Replace nouns and refer to people, things and ownership."),
        ("relative-clauses", "other-grammar", "Relative Clauses", "Mệnh đề quan hệ", "Define nouns or add information with relative clauses."),
        ("modal-verbs", "other-grammar", "Modal Verbs", "Động từ khuyết thiếu", "Express ability, possibility, obligation and advice."),
        ("gerunds-infinitives", "other-grammar", "Gerunds and Infinitives", "Danh động từ và động từ nguyên mẫu", "Choose verb patterns and understand meaning changes."),
        ("reported-speech", "other-grammar", "Reported Speech", "Câu tường thuật", "Report statements, questions and instructions."),
        ("conjunctions", "other-grammar", "Conjunctions", "Liên từ", "Connect clauses and organize relationships between ideas."),
        ("additional-topics", "other-grammar", "Additional Topics", "Chủ điểm bổ sung", "Agreement, questions, adverbs and advanced structures.")
    ];

    public static string Build()
    {
        var assembly = typeof(GrammarCurriculumSql).Assembly;
        var sql = new StringBuilder();
        short topicOrder = 1;
        foreach (var topic in Topics)
        {
            var id = StableGuid("topic:" + topic.Slug);
            var parent = topic.Parent is null ? "NULL" : $"(SELECT id FROM grammar_topics WHERE slug={Q(topic.Parent)})";
            sql.AppendLine($"INSERT INTO grammar_topics (id,parent_id,name,name_vi,slug,description,display_order,is_active,created_at) VALUES ('{id}'::uuid,{parent},{Q(topic.Name)},{Q(topic.Vi)},{Q(topic.Slug)},{Q(topic.Description)},{topicOrder},true,now()) ON CONFLICT (slug) DO UPDATE SET parent_id=EXCLUDED.parent_id,name=EXCLUDED.name,name_vi=EXCLUDED.name_vi,description=EXCLUDED.description,display_order=EXCLUDED.display_order,is_active=true,updated_at=now();");
            topicOrder++;
        }
        short order = 1;
        var resources = assembly.GetManifestResourceNames().Where(x => x.Contains("Data.Grammar", StringComparison.Ordinal) && x.Contains("curriculum", StringComparison.OrdinalIgnoreCase) && x.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x, StringComparer.Ordinal);
        foreach (var resource in resources)
        {
            using var stream = assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException($"Grammar curriculum resource {resource} was not found.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (reader.ReadLine() is { } line)
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
                var c = line.Split('|');
                if (c.Length < 8) throw new InvalidOperationException($"Invalid Grammar curriculum row in {resource}: {line}");
                string V(int i) => i < c.Length ? c[i].Trim() : string.Empty;
                var slug = V(0); var topic = V(1); var title = V(2); var titleVi = V(3);
                var level = V(4); var description = V(5); var definition = V(6); var formula = V(7);
                var usage = Split(V(8)); if (usage.Length == 0) usage = [$"Use {title} in the contexts described by its form and meaning."];
                var signals = Split(V(9)); var mistake = V(10);
                if (string.IsNullOrWhiteSpace(mistake)) mistake = $"Check the form and sentence context for {title}; do not choose by translation alone.";
                var example = V(11).Split('~');
                var examples = new List<object> { new { englishSentence = example.ElementAtOrDefault(0) ?? $"Study the pattern: {formula}.", vietnameseTranslation = example.ElementAtOrDefault(1) ?? $"Hãy xem mẫu: {formula}.", grammarHighlight = example.ElementAtOrDefault(2) ?? formula, explanation = example.ElementAtOrDefault(3) ?? definition } };
                if (ExtraTenseExamples.TryGetValue(slug, out var extra)) examples.Add(new { englishSentence = extra.En, vietnameseTranslation = extra.Vi, grammarHighlight = extra.Highlight, explanation = extra.Why });
                var affirmative = V(17); var negative = V(18); var question = V(19);
                var quizPrompt = V(12); var quizAnswer = V(13); var quizWrong1 = V(14); var quizWrong2 = V(15); var quizWrong3 = V(16);
                if (WordFormQuizzes.TryGetValue(slug, out var wordFormQuiz))
                {
                    quizPrompt = wordFormQuiz.Prompt; quizAnswer = wordFormQuiz.Answer;
                    quizWrong1 = wordFormQuiz.Wrong1; quizWrong2 = wordFormQuiz.Wrong2; quizWrong3 = wordFormQuiz.Wrong3;
                }
                var theory = new
                {
                    introduction = definition, definition, formula,
                    affirmative = EmptyToNull(affirmative), negative = EmptyToNull(negative), question = EmptyToNull(question),
                    usage, signalWords = signals, commonMistakes = new[] { mistake }, notes = new[] { mistake },
                    exercises = new[]
                    {
                        Exercise("q1", string.IsNullOrWhiteSpace(quizPrompt) ? $"Which pattern is correct for {title}?" : quizPrompt, [string.IsNullOrWhiteSpace(quizAnswer) ? formula : quizAnswer, string.IsNullOrWhiteSpace(quizWrong1) ? "subject + unrelated verb form" : quizWrong1, string.IsNullOrWhiteSpace(quizWrong2) ? "wrong auxiliary + wrong verb form" : quizWrong2, string.IsNullOrWhiteSpace(quizWrong3) ? "adjective + noun only" : quizWrong3], definition),
                        Exercise("q2", $"Which core pattern describes {title}?", [formula, "subject + unrelated verb form", "wrong auxiliary + wrong verb form", "adjective + noun only"], definition),
                        Exercise("q3", $"Which common mistake should you avoid in {title}?", [mistake, "Ignore the meaning and choose a form at random.", "Change the tense without changing its auxiliary.", "Use every signal word as an absolute rule."], definition)
                    }
                };
                var examplesJson = JsonSerializer.Serialize(examples, JsonOptions);
                var theoryJson = JsonSerializer.Serialize(theory, JsonOptions);
                var id = StableGuid("lesson:" + slug);
                sql.AppendLine($"INSERT INTO grammar_lessons (id,topic_id,quiz_id,title,title_vi,slug,description,cefr_level,estimated_minutes,display_order,theory_json,examples_json,is_published,content_version,created_at) SELECT '{id}'::uuid,t.id,NULL,{Q(title)},{Q(titleVi)},{Q(slug)},{Q(description)},{Q(level)},10,{order},{Q(theoryJson)}::jsonb,{Q(examplesJson)}::jsonb,true,2,now() FROM grammar_topics t WHERE t.slug={Q(topic)} ON CONFLICT (slug) DO UPDATE SET topic_id=EXCLUDED.topic_id,title=EXCLUDED.title,title_vi=EXCLUDED.title_vi,description=EXCLUDED.description,cefr_level=EXCLUDED.cefr_level,theory_json=EXCLUDED.theory_json,examples_json=EXCLUDED.examples_json,is_published=true,content_version=2,updated_at=now();");
                order++;
            }
        }
        return sql.ToString();
    }

    private static object Exercise(string id, string prompt, string[] choices, string explanation) => new
    {
        id, prompt, correctKey = "A", explanation,
        options = choices.Select((text, i) => new { key = ((char)('A' + i)).ToString(), text })
    };
    private static string[] Split(string value) => value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value;
    private static string Q(string value) => "'" + value.Replace("'", "''") + "'";
    private static Guid StableGuid(string value) => new(SHA256.HashData(Encoding.UTF8.GetBytes(value))[..16]);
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
            var exercises = lesson.Exercises.Select((exercise, index) =>
            {
                var shuffled = ShuffleOptions(exercise.Options, $"{lesson.Slug}:complete-{index + 1}");
                var correctIndex = Array.IndexOf(shuffled, exercise.Answer);
                if (correctIndex < 0)
                    throw new InvalidOperationException($"Missing correct answer after shuffle in {lesson.Slug}.");

                return new
                {
                    id = $"complete-{index + 1}",
                    prompt = exercise.Prompt,
                    correctKey = ((char)('A' + correctIndex)).ToString(),
                    explanation = exercise.Explanation,
                    options = shuffled.Select((text, optionIndex) => new
                    {
                        key = ((char)('A' + optionIndex)).ToString(),
                        text
                    })
                };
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

    private static string[] ShuffleOptions(string[] options, string seedKey)
    {
        var shuffled = (string[])options.Clone();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seedKey));
        for (int i = shuffled.Length - 1; i > 0; i--)
        {
            uint r = BitConverter.ToUInt32(hash, i * 4);
            int j = (int)(r % (uint)(i + 1));
            (shuffled[i], shuffled[j]) = (shuffled[j], shuffled[i]);
        }
        return shuffled;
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
