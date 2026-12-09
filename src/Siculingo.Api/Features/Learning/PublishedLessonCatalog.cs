using Microsoft.EntityFrameworkCore;
using Siculingo.Infrastructure.Persistence;

namespace Siculingo.Api.Features.Learning;

internal sealed class PublishedLessonPosition
{
    public Guid Id { get; init; }
    public required string Title { get; init; }
    public Guid CourseId { get; init; }
    public required string CourseCode { get; init; }
    public int SectionOrder { get; init; }
    public int UnitOrder { get; init; }
    public int LessonOrder { get; init; }
}

internal static class PublishedLessonCatalog
{
    public static IQueryable<PublishedLessonPosition> Query(SiculingoDbContext db) =>
        from course in db.Courses.AsNoTracking()
        where course.IsPublished
        from section in course.Sections
        where section.IsPublished
        from unit in section.Units
        where unit.IsPublished
        from lesson in unit.Lessons
        where lesson.IsPublished && lesson.PublishedSnapshotJson != null
        select new PublishedLessonPosition
        {
            Id = lesson.Id, Title = lesson.Title, CourseId = course.Id, CourseCode = course.Code,
            SectionOrder = section.SortOrder, UnitOrder = unit.SortOrder, LessonOrder = lesson.SortOrder
        };

    public static IOrderedQueryable<PublishedLessonPosition> InOrder(this IQueryable<PublishedLessonPosition> lessons) =>
        lessons.OrderBy(item => item.CourseCode).ThenBy(item => item.SectionOrder)
            .ThenBy(item => item.UnitOrder).ThenBy(item => item.LessonOrder);

    public static IQueryable<PublishedLessonPosition> Before(
        this IQueryable<PublishedLessonPosition> lessons, PublishedLessonPosition target) =>
        lessons.Where(item => item.CourseId == target.CourseId &&
            (item.SectionOrder < target.SectionOrder ||
             (item.SectionOrder == target.SectionOrder &&
              (item.UnitOrder < target.UnitOrder ||
               (item.UnitOrder == target.UnitOrder && item.LessonOrder < target.LessonOrder)))));
}
