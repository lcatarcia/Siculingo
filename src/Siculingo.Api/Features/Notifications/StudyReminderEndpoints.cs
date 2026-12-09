using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Siculingo.Api.Common;
using Siculingo.Api.Features.Accounts;
using Siculingo.Domain.Gamification;
using Siculingo.Infrastructure.Accounts;
using Siculingo.Infrastructure.Persistence;

namespace Siculingo.Api.Features.Notifications;

public static class StudyReminderEndpoints
{
    public static void AddStudyReminders(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StudyPushOptions>().Bind(configuration.GetSection("StudyPush"))
            .Validate(options => !options.Enabled || options.IsConfigured(),
                "StudyPush requires VAPID keys, subject and a dispatch token when enabled.")
            .ValidateOnStart();
        services.AddHttpClient(StudyReminderDispatcher.ClientName, client => client.Timeout = TimeSpan.FromSeconds(5))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
        services.AddScoped<StudyReminderDispatcher>();
    }

    public static void MapStudyReminders(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/notifications").WithTags("Notifications");
        var preferences = group.MapGroup("/study").RequireAuthorization().AddEndpointFilter<AccountAntiforgeryFilter>();
        preferences.MapGet("", GetSettings).WithName("GetStudyReminderSettings").ProducesProblem(401);
        preferences.MapPost("", SetSettings).WithName("SetStudyReminderSettings")
            .ProducesProblem(400).ProducesProblem(401).ProducesProblem(403).ProducesProblem(409).ProducesProblem(503);
        group.MapPost("/dispatch", Dispatch).AllowAnonymous().ExcludeFromDescription();
    }

    private static async Task<Results<Ok<StudyReminderSettings>, UnauthorizedHttpResult>> GetSettings(
        ClaimsPrincipal principal, SiculingoDbContext db, UserManager<ApplicationUser> users,
        IOptions<StudyPushOptions> options, CancellationToken cancellationToken)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return TypedResults.Unauthorized();
        var reminder = await db.StudyReminders.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == user.Id, cancellationToken);
        return TypedResults.Ok(BuildSettings(reminder, user.SecurityStamp, options.Value));
    }

    private static async Task<Results<Ok<StudyReminderSettings>, UnauthorizedHttpResult, ProblemHttpResult>> SetSettings(
        SetStudyReminderRequest request, ClaimsPrincipal principal, SiculingoDbContext db,
        UserManager<ApplicationUser> users, IOptions<StudyPushOptions> options, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(users.GetUserId(principal), out var userId))
            return TypedResults.Unauthorized();
        var subscription = request.Subscription;
        var preferences = request.Preferences;
        if (preferences is null || !(preferences.Midday || preferences.Evening) || !(preferences.Streak || preferences.Practice))
            return TypedResults.Problem(statusCode: 400, title: "Preferenze non valide",
                detail: "Mantieni almeno una fascia e un tipo di promemoria nelle preferenze.");
        if (subscription is not null && (!preferences.Enabled || !StudyPushOptions.IsPushEndpoint(subscription.Endpoint) ||
                                         !StudyPushOptions.ValidSubscriptionKeys(subscription.P256dh, subscription.Auth)))
            return TypedResults.Problem(statusCode: 400, title: "Iscrizione alle notifiche non valida");
        if (subscription is not null && !options.Value.Enabled)
            return TypedResults.Problem(statusCode: 503, title: "Promemoria al momento non disponibili");

        try
        {
            await using var transaction = await SqlConcurrencyLock.BeginUserTransactionAsync(db, userId, cancellationToken);
            var stamp = await db.Users.Where(x => x.Id == userId && !x.IsSuspended)
                .Select(x => x.SecurityStamp).SingleOrDefaultAsync(cancellationToken);
            if (stamp is null || stamp != principal.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType))
                return TypedResults.Unauthorized();

            var reminder = await db.StudyReminders.SingleOrDefaultAsync(x => x.UserId == userId, cancellationToken);
            if (reminder is null)
            {
                reminder = new StudyReminder { UserId = userId };
                db.StudyReminders.Add(reminder);
            }
            reminder.Enabled = preferences.Enabled;
            reminder.Midday = preferences.Midday;
            reminder.Evening = preferences.Evening;
            reminder.Streak = preferences.Streak;
            reminder.Practice = preferences.Practice;
            if (!preferences.Enabled)
                reminder.Disconnect();
            else if (subscription is not null)
            {
                reminder.Endpoint = new Uri(subscription.Endpoint!).AbsoluteUri;
                reminder.EndpointHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(reminder.Endpoint)));
                reminder.PublicKey = subscription.P256dh;
                reminder.AuthSecret = subscription.Auth;
                reminder.SecurityStamp = stamp;
            }
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return TypedResults.Ok(BuildSettings(reminder, stamp, options.Value));
        }
        catch (Exception error) when (SqlConcurrencyLock.IsConcurrencyConflict(error))
        {
            return TypedResults.Problem(statusCode: 409, title: "Promemoria non aggiornati",
                detail: "Se il browser è associato a un altro account, disattiva prima i suoi promemoria.");
        }
    }

    private static Task<IResult> Dispatch(HttpContext context, IOptions<StudyPushOptions> options,
        StudyReminderDispatcher dispatcher, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return Task.FromResult<IResult>(TypedResults.NotFound());
        if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization.ToString(), out var header) ||
            !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) ||
            !options.Value.Authorizes(header.Parameter))
            return Task.FromResult<IResult>(TypedResults.Unauthorized());
        return DispatchBatch();

        async Task<IResult> DispatchBatch() => TypedResults.Ok(await dispatcher.DispatchAsync(cancellationToken));
    }

    private static StudyReminderSettings BuildSettings(StudyReminder? reminder, string? stamp, StudyPushOptions options)
    {
        reminder ??= new StudyReminder();
        return new(options.Enabled, reminder.Enabled && reminder.EndpointHash is not null && reminder.SecurityStamp == stamp,
            new(reminder.Enabled, reminder.Midday, reminder.Evening, reminder.Streak, reminder.Practice),
            options.Enabled ? options.VapidPublicKey : null);
    }
}

public sealed record StudyReminderSettings(
    bool Available, bool Subscribed, StudyReminderPreferences Preferences, string? VapidPublicKey);
public sealed record StudyReminderPreferences(bool Enabled, bool Midday, bool Evening, bool Streak, bool Practice);
public sealed record SetStudyReminderRequest(StudyReminderPreferences? Preferences, StudyPushSubscription? Subscription);
public sealed record StudyPushSubscription(string? Endpoint, string? P256dh, string? Auth);
