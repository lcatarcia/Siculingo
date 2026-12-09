using System.Net;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Siculingo.Api.Common;
using Siculingo.Domain.Gamification;
using Siculingo.Domain.Learning;
using Siculingo.Infrastructure.Persistence;

namespace Siculingo.Api.Features.Notifications;

public sealed class StudyReminderDispatcher(SiculingoDbContext db, IHttpClientFactory clients, TimeProvider clock,
    IOptions<StudyPushOptions> options, ILogger<StudyReminderDispatcher> logger)
{
    public const string ClientName = "StudyWebPush";
    private const int BatchSize = 12;

    public async Task<StudyReminderDispatchResult> DispatchAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var local = StudyReminderPolicy.LocalTime(now);
        if (!StudyReminderPolicy.IsAllowedHour(local.Hour))
            return new(0, 0, 0, false);

        var candidates = await EligibleReminders(local).OrderBy(target => target.Reminder.LastAttemptUtc)
            .ThenBy(target => target.Reminder.UserId).Select(target => target.Reminder.UserId)
            .Take(BatchSize + 1).ToListAsync(cancellationToken);

        if (candidates.Count == 0)
            return new(0, 0, 0, false);

        using var client = clients.CreateClient(ClientName);
        var push = new PushServiceClient(client) { AutoRetryAfter = false };
        using var vapid = new VapidAuthentication(options.Value.VapidPublicKey, options.Value.VapidPrivateKey)
        {
            Subject = options.Value.VapidSubject
        };
        var sent = 0;
        var expired = 0;
        var failed = 0;
        foreach (var userId in candidates.Take(BatchSize))
        {
            if (StudyReminderPolicy.LocalTime(clock.GetUtcNow()).Hour != local.Hour)
                return new(sent, expired, failed, false);
            var delivery = await ClaimAsync(userId, cancellationToken);
            if (delivery is null) continue;
            try
            {
                await push.RequestPushMessageDeliveryAsync(delivery.Subscription, delivery.Message, vapid, cancellationToken);
                sent++;
            }
            catch (PushServiceClientException error) when (error.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
            {
                expired++;
                await db.StudyReminders.Where(x => x.UserId == userId && x.Endpoint == delivery.Subscription.Endpoint)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.Endpoint, (string?)null)
                        .SetProperty(x => x.EndpointHash, (string?)null).SetProperty(x => x.PublicKey, (string?)null)
                        .SetProperty(x => x.AuthSecret, (string?)null).SetProperty(x => x.SecurityStamp, (string?)null),
                        cancellationToken);
            }
            catch (PushServiceClientException error)
            {
                failed++;
                logger.LogWarning("Web Push provider rejected a study reminder: {StatusCode}.", error.StatusCode);
            }
            catch (HttpRequestException)
            {
                failed++;
                logger.LogWarning("Could not contact the Web Push provider for a study reminder.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
                logger.LogWarning("Web Push provider timed out for a study reminder.");
            }
        }

        return new(sent, expired, failed, candidates.Count > BatchSize);
    }

    private async Task<Delivery?> ClaimAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await SqlConcurrencyLock.BeginUserTransactionAsync(db, userId, cancellationToken);
        var now = clock.GetUtcNow();
        var local = StudyReminderPolicy.LocalTime(now);
        if (!StudyReminderPolicy.IsAllowedHour(local.Hour)) return null;
        var target = await EligibleReminders(local)
            .SingleOrDefaultAsync(candidate => candidate.Reminder.UserId == userId, cancellationToken);
        if (target?.Kind is not { } kind ||
            target.Reminder is not { Endpoint: { } endpoint, PublicKey: { } key, AuthSecret: { } auth } ||
            !StudyPushOptions.IsPushEndpoint(endpoint))
            return null;

        // Reserve before contacting the provider: an interrupted request is never sent a second time.
        target.Reminder.PreviousAttemptUtc = target.Reminder.LastAttemptUtc;
        target.Reminder.LastAttemptUtc = now;
        target.Reminder.LastAttemptKind = kind;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        db.Entry(target.Reminder).State = EntityState.Detached;

        var subscription = new PushSubscription { Endpoint = endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, key);
        subscription.SetKey(PushEncryptionKeyName.Auth, auth);
        var message = new PushMessage(kind)
        {
            Topic = "siculingo-study",
            TimeToLive = Math.Min(900, 3599 - local.Minute * 60 - local.Second),
            Urgency = PushMessageUrgency.Low
        };
        return new(subscription, message);
    }

    private IQueryable<ReminderCandidate> EligibleReminders(DateTimeOffset local)
    {
        var today = DateOnly.FromDateTime(local.DateTime);
        var yesterday = today.AddDays(-1);
        var threeDaysAgo = today.AddDays(-3);
        var startOfDay = StudyReminderPolicy.StartOfLocalDay(today);
        var startOfHour = StudyReminderPolicy.StartOfLocalHour(local);
        var midday = local.Hour == StudyReminderPolicy.MiddayHour;
        var activeToday = AttemptsWithAnswersSince(startOfDay);

        return from reminder in db.StudyReminders
               join user in db.Users on reminder.UserId equals user.Id
               join streak in db.UserStreaks on reminder.UserId equals streak.UserId
               where reminder.Enabled && reminder.EndpointHash != null && !user.IsSuspended &&
                     reminder.SecurityStamp == user.SecurityStamp && (midday ? reminder.Midday : reminder.Evening) &&
                     (reminder.LastAttemptUtc == null || reminder.LastAttemptUtc < startOfHour) &&
                     (reminder.PreviousAttemptUtc == null || reminder.PreviousAttemptUtc < startOfDay) &&
                     !activeToday.Any(attempt => attempt.UserId == reminder.UserId)
               let kind = streak.LastActivityDateLocal == threeDaysAgo && reminder.Practice
                          ? StudyReminderPolicy.Practice
                          : streak.LastActivityDateLocal != yesterday ? null
                          : reminder.Streak && streak.CurrentStreak >= 2 && (!midday || !reminder.Evening || !reminder.Practice)
                              ? StudyReminderPolicy.Streak
                              : reminder.Practice ? StudyReminderPolicy.Study : null
               where kind != null && (reminder.LastAttemptUtc == null || reminder.LastAttemptUtc < startOfDay ||
                                      reminder.LastAttemptKind != kind)
               select new ReminderCandidate { Reminder = reminder, Kind = kind };
    }

    private IQueryable<LessonAttempt> AttemptsWithAnswersSince(DateTimeOffset start) =>
        db.LessonAttempts.Where(attempt => attempt.Answers.Any(answer => answer.AnsweredAtUtc >= start));

    private sealed record Delivery(PushSubscription Subscription, PushMessage Message);
    private sealed class ReminderCandidate
    {
        public required StudyReminder Reminder { get; init; }
        public string? Kind { get; init; }
    }
}

public sealed record StudyReminderDispatchResult(int Sent, int Expired, int Failed, bool More);
