using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siculingo.Infrastructure.Editorial;
using Siculingo.Infrastructure.Persistence;

namespace Siculingo.Api.Features.Administration;

public sealed record ReportedExerciseDto(string Kind, string Prompt, IReadOnlyList<string> Details, string Explanation);

internal static class ReportedExerciseContext
{
    public static async Task<Dictionary<(Guid LessonId, string ExerciseId), ReportedExerciseDto>> LoadAsync(
        SiculingoDbContext db,
        IReadOnlyCollection<(Guid LessonId, string ExerciseId)> targets,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<(Guid, string), ReportedExerciseDto>();
        if (targets.Count == 0)
            return result;

        var lessonIds = targets.Select(target => target.LessonId).Distinct().ToList();
        var snapshots = await db.Lessons.AsNoTracking()
            .Where(lesson => lessonIds.Contains(lesson.Id))
            .Select(lesson => new { lesson.Id, lesson.PublishedSnapshotJson, lesson.EditorialDraftJson })
            .ToListAsync(cancellationToken);

        foreach (var snapshot in snapshots)
        {
            var json = snapshot.PublishedSnapshotJson ?? snapshot.EditorialDraftJson;
            if (json is null)
                continue;

            PilotLessonDraft lesson;
            try
            {
                lesson = PilotDraft.ParseLesson(json);
            }
            catch (Exception error) when (error is JsonException or InvalidDataException)
            {
                continue;
            }

            foreach (var target in targets.Where(target => target.LessonId == snapshot.Id))
            {
                var exercise = lesson.Exercises.FirstOrDefault(item => item.Id == target.ExerciseId);
                if (exercise is not null)
                    result[target] = Describe(exercise);
            }
        }

        return result;
    }

    private static ReportedExerciseDto Describe(ExerciseDraft exercise) => exercise switch
    {
        ChoiceDraft choice => new("choice", choice.Prompt, Options(choice.Options, choice.CorrectOptionIndex), choice.Explanation),
        FillBlankDraft fill => new("fillBlank", fill.Prompt,
            [$"Frase: {fill.TextWithGap}", .. Options(fill.Options, fill.CorrectOptionIndex)], fill.Explanation),
        MatchingDraft matching => new("matching", matching.Prompt,
            matching.Pairs.Select(pair => $"{pair.Left} → {pair.Right}").ToList(), matching.Explanation),
        TranslationDraft translation => new("guidedTranslation", translation.Prompt,
            [$"Risposta corretta: {string.Join(' ', translation.AnswerTokens)}",
             $"Parole disponibili: {string.Join(" · ", translation.Tokens)}"], translation.Explanation),
        PronunciationDraft pronunciation => new("pronunciation", pronunciation.Prompt,
            [$"Frase: {pronunciation.Phrase}", .. Options(pronunciation.WrittenOptions, pronunciation.CorrectOptionIndex)],
            pronunciation.Explanation),
        DictationDraft dictation => new("dictation", dictation.Prompt,
            [$"Frase da scrivere: {dictation.Phrase}", $"Significato: {dictation.Meaning}",
             $"Parole disponibili: {string.Join(" · ", dictation.Tiles)}"], dictation.Explanation),
        AudioContextDraft audioContext => new("audioContext", audioContext.Prompt,
            [$"Frase: {audioContext.Phrase}", .. Options(audioContext.Options, audioContext.CorrectOptionIndex)],
            audioContext.Explanation),
        _ => new("unknown", exercise.Prompt, [], exercise.Explanation)
    };

    private static List<string> Options(List<string> options, int correctIndex) =>
        options.Select((option, index) => index == correctIndex ? $"✓ {option} (corretta)" : $"• {option}").ToList();
}
