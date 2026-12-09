using Siculingo.Api.Features.Gamification;

namespace Siculingo.Api.Features.Notifications;

public static class StudyReminderPolicy
{
    public const int MiddayHour = 13;
    public const int EveningHour = 19;
    public const string Streak = "streak";
    public const string Study = "study";
    public const string Practice = "practice";
    private static readonly TimeZoneInfo Rome = GamificationCalculator.ResolveTimeZone(null);

    public static DateTimeOffset LocalTime(DateTimeOffset now) => TimeZoneInfo.ConvertTime(now, Rome);

    public static DateTimeOffset StartOfLocalDay(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Rome);

    public static bool IsAllowedHour(int hour) => hour is MiddayHour or EveningHour;

    public static DateTimeOffset StartOfLocalHour(DateTimeOffset local) =>
        new(local.Year, local.Month, local.Day, local.Hour, 0, 0, local.Offset);
}
