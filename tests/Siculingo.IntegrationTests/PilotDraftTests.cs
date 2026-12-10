using System.Text.Json.Nodes;
using Siculingo.Infrastructure.Editorial;

namespace Siculingo.IntegrationTests;

public sealed class PilotDraftTests
{
    [Fact]
    public async Task Pilot_has_five_lessons_with_eight_to_twelve_valid_exercises_and_all_four_formats()
    {
        var draft = PilotDraft.Parse(await ReadDraft());
        Assert.Equal(5, draft.Lessons.Count);
        Assert.All(draft.Lessons, lesson =>
        {
            Assert.InRange(lesson.Exercises.Count, 8, 12);
            Assert.Contains(lesson.Exercises, exercise => exercise is ChoiceDraft);
            Assert.Contains(lesson.Exercises, exercise => exercise is MatchingDraft);
            Assert.Contains(lesson.Exercises, exercise => exercise is TranslationDraft);
            Assert.Contains(lesson.Exercises, exercise => exercise is FillBlankDraft);
        });
    }

    [Theory]
    [InlineData("unknown-status")]
    [InlineData("missing-lesson")]
    [InlineData("too-few-exercises")]
    [InlineData("duplicate-id")]
    [InlineData("invalid-choice")]
    [InlineData("duplicate-pair")]
    [InlineData("unavailable-token")]
    [InlineData("missing-gap")]
    public async Task Invalid_editorial_structure_cannot_be_imported(string scenario)
    {
        var json = JsonNode.Parse(await ReadDraft())!;
        var lessons = json["lessons"]!.AsArray();
        var exercises = lessons[0]!["exercises"]!.AsArray();
        switch (scenario)
        {
            case "unknown-status": json["reviewStatus"] = "auto-published"; break;
            case "missing-lesson": lessons.RemoveAt(4); break;
            case "too-few-exercises": exercises.RemoveAt(7); break;
            case "duplicate-id": exercises[1]!["id"] = exercises[0]!["id"]!.GetValue<string>(); break;
            case "invalid-choice": exercises[0]!["correctOptionIndex"] = 20; break;
            case "duplicate-pair": exercises[2]!["pairs"]![1]!["left"] = exercises[2]!["pairs"]![0]!["left"]!.GetValue<string>(); break;
            case "unavailable-token": exercises[4]!["answerTokens"]![0] = "tessera assente"; break;
            case "missing-gap": exercises[6]!["textWithGap"] = "nessuno spazio"; break;
        }
        Assert.Throws<InvalidDataException>(() => PilotDraft.Parse(json.ToJsonString()));
    }

    [Theory]
    [InlineData("01-saluti-in-giro.json", 1)]
    [InlineData("02-presentazioni.json", 2)]
    [InlineData("03-reazioni.json", 3)]
    public async Task Audio_lessons_pair_every_clip_with_a_dictation_and_a_context_exercise(string fileName, int step)
    {
        var lesson = PilotDraft.ParseLesson(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial", fileName)));
        var approvedPilot = PilotDraft.Parse(await ReadDraft());
        Assert.Equal(approvedPilot.Lessons[step - 1].Id, lesson.Id);
        Assert.Equal(8, lesson.Exercises.Count);

        var dictations = lesson.Exercises.OfType<DictationDraft>().ToList();
        var contexts = lesson.Exercises.OfType<AudioContextDraft>().ToList();
        Assert.Equal(4, dictations.Count);
        Assert.Equal(4, contexts.Count);
        Assert.Equal(dictations.Select(item => item.AudioId).Order(), contexts.Select(item => item.AudioId).Order());
        var expectedClips = Enumerable.Range((step - 1) * 4 + 1, 4).Select(number => $"CAT-{number:00}");
        Assert.Equal(expectedClips, dictations.Select(item => item.AudioId).Order());
        Assert.All(dictations, dictation =>
            Assert.Equal(dictation.Phrase, contexts.Single(context => context.AudioId == dictation.AudioId).Phrase));
        Assert.All(dictations, dictation =>
            Assert.True(lesson.Exercises.ToList().FindIndex(item => item.Id == dictation.Id)
                < lesson.Exercises.ToList().FindIndex(item => item is AudioContextDraft context && context.AudioId == dictation.AudioId)));
    }

    [Fact]
    public async Task Proverbs_lesson_is_a_valid_editorial_payload()
    {
        var lesson = PilotDraft.ParseLesson(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial", "06-proverbi.json")));
        Assert.DoesNotContain(approvedPilotIds(await ReadDraft()), id => id == lesson.Id);
        Assert.Equal(4, lesson.Exercises.Select(exercise => exercise.GetType()).Distinct().Count());
    }

    [Fact]
    public async Task Legacy_pronunciation_lessons_remain_readable()
    {
        var lesson = PilotDraft.ParseLesson(await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "legacy-pronunciation-lesson.json")));
        Assert.Equal(4, lesson.Exercises.OfType<PronunciationDraft>().Count());
    }

    [Theory]
    [InlineData("Talè!", "tale", true)]
    [InlineData("Accussì accussì. E tu?", "  ACCUSSI   accussi e TU ", true)]
    [InlineData("Amunìnni peri peri!", "amunìnni, peri peri", true)]
    [InlineData("Staju beni", "stajubeni", false)]
    [InlineData("Staju beni", "staju", false)]
    [InlineData("Staju beni", "", false)]
    [InlineData("Staju beni", "?!", false)]
    public void Dictation_ignores_case_accents_punctuation_and_spaces_only(string phrase, string answer, bool expected) =>
        Assert.Equal(expected, DictationText.Matches(phrase, answer));

    [Theory]
    [InlineData("../secret")]
    [InlineData("CAT 01")]
    [InlineData("")]
    public void Audio_ids_cannot_escape_the_reference_directory(string audioId) =>
        Assert.False(AudioClip.ValidId(audioId));

    private static IEnumerable<Guid> approvedPilotIds(string json) => PilotDraft.Parse(json).Lessons.Select(lesson => lesson.Id);

    private static Task<string> ReadDraft() =>
        File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "pilot-greetings.v1.json"));
}
