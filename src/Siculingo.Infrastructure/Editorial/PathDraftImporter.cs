using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Siculingo.Domain.Learning;
using Siculingo.Infrastructure.Persistence;

namespace Siculingo.Infrastructure.Editorial;

public static class PathDraftImporter
{
    public static async Task<bool> ImportAsync(
        SiculingoDbContext db, string json, CancellationToken cancellationToken = default)
    {
        var draft = Parse(json);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var section = await db.CourseSections
            .Include(item => item.Units).ThenInclude(unit => unit.Lessons)
            .AsSplitQuery()
            .SingleOrDefaultAsync(item => item.SortOrder == 0 &&
                db.Courses.Any(course => course.Id == item.CourseId && course.Code == PilotDraftImporter.CourseCode
                    && course.IsPublished), cancellationToken)
            ?? throw new InvalidOperationException("Set up the published pilot course before importing follow-on units.");

        var unitIds = draft.Units.Select(unit => unit.Id).ToHashSet();
        var existing = section.Units.Where(unit => unitIds.Contains(unit.Id)).OrderBy(unit => unit.SortOrder).ToList();
        if (existing.Count > 0)
        {
            if (existing.Count != draft.Units.Count || existing.Where((unit, index) =>
                unit.Id != draft.Units[index].Id ||
                !draft.Units[index].Lessons.All(lesson => unit.Lessons.Any(item => item.Id == lesson.Id))).Any())
                throw new InvalidOperationException("Existing follow-on units do not match the draft layout. No changes were made.");

            await transaction.CommitAsync(cancellationToken);
            return false;
        }

        var lastPosition = section.Units.Select(unit => unit.SortOrder).DefaultIfEmpty().Max();
        db.LearningUnits.AddRange(draft.Units.Select((unit, index) => new LearningUnit
        {
            Id = unit.Id,
            CourseSectionId = section.Id,
            Title = unit.Title,
            SortOrder = lastPosition + index + 1,
            Lessons = unit.Lessons.Select((lesson, step) => new Lesson
            {
                Id = lesson.Id,
                Title = lesson.Title,
                SortOrder = step + 1,
                EditorialDraftJson = PilotDraftImporter.SerializeLesson(lesson)
            }).ToList()
        }));

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private static PathDraft Parse(string json)
    {
        var draft = JsonSerializer.Deserialize<PathDraft>(json, PilotDraft.JsonOptions);
        if (draft is not { Version: 1, ReviewStatus: PilotDraft.PendingReviewStatus, Units: { Count: > 0 } }
            || draft.Units.Any(unit => unit is null || unit.Id == Guid.Empty || !PilotDraft.ValidText(unit.Title, 160)
                || unit.Lessons is not { Count: > 0 } || unit.Lessons.Any(lesson => lesson is null))
            || draft.Units.Select(unit => unit.Id).Distinct().Count() != draft.Units.Count)
            throw new InvalidDataException("Expected version 1 and distinct follow-on units pending linguistic review.");

        var lessons = draft.Units.SelectMany(unit => unit.Lessons).ToList();
        if (lessons.Select(lesson => lesson.Id).Distinct().Count() != lessons.Count)
            throw new InvalidDataException("Follow-on lesson IDs must be unique.");
        foreach (var lesson in lessons)
            PilotDraft.ValidateLesson(lesson);
        return draft;
    }

    private sealed record PathDraft(int Version, string ReviewStatus, List<UnitDraft> Units);
    private sealed record UnitDraft(Guid Id, string Title, List<PilotLessonDraft> Lessons);
}
