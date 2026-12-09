using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Siculingo.Api.Features.Accounts;
using Siculingo.Api.Features.Notifications;
using Siculingo.Domain.Gamification;
using Siculingo.Domain.Learning;
using Siculingo.Infrastructure.Editorial;

namespace Siculingo.IntegrationTests;

public sealed class StudyReminderTests : IAsyncLifetime
{
    private const string Preferences = "/api/v1/notifications/study";
    private const string DispatchPath = "/api/v1/notifications/dispatch";
    private static readonly StudyReminderPreferences BothSlots = new(true, true, true, true, true);
    private readonly string dispatchToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 9, 18, 17, 0, TimeSpan.Zero));
    private readonly RecordingPushHandler delivery = new();
    private readonly DatabaseApiFactory database;
    private readonly WebApplicationFactory<Program> app;

    public StudyReminderTests()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pair = key.ExportParameters(true);
        database = new DatabaseApiFactory(clock, new Dictionary<string, string?>
        {
            ["StudyPush:Enabled"] = "true",
            ["StudyPush:VapidSubject"] = "mailto:test@example.invalid",
            ["StudyPush:VapidPublicKey"] = ExportPublicKey(pair),
            ["StudyPush:VapidPrivateKey"] = WebEncoders.Base64UrlEncode(pair.D!),
            ["StudyPush:DispatchToken"] = dispatchToken
        });
        app = database.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddHttpClient(StudyReminderDispatcher.ClientName).ConfigurePrimaryHttpMessageHandler(() => delivery)));
    }

    public async Task InitializeAsync()
    {
        await using var db = database.CreateDbContext();
        await db.Database.MigrateAsync();
    }

    [Fact]
    public async Task Default_preferences_need_a_browser_subscription_and_being_active_today_prevents_delivery()
    {
        using var client = app.CreateClient();
        using var unauthenticated = await client.GetAsync(Preferences);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        await Register(client);
        var settings = (await client.GetFromJsonAsync<StudyReminderSettings>(Preferences))!;
        Assert.Equal(new StudyReminderPreferences(true, false, true, true, true), settings.Preferences);
        Assert.False(settings.Subscribed);
        await SetActivity(daysAgo: 1);
        Assert.Equal(0, (await Dispatch(client)).Sent);

        var subscription = MakeSubscription();
        using var unsafeEndpoint = await Post(client, Preferences, new SetStudyReminderRequest(settings.Preferences,
            subscription with { Endpoint = "https://fcm.googleapis.com.example.invalid/fcm/send/test" }));
        Assert.Equal(HttpStatusCode.BadRequest, unsafeEndpoint.StatusCode);
        using var noCsrf = await client.PostAsJsonAsync(Preferences, new SetStudyReminderRequest(settings.Preferences, subscription));
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
        Assert.True((await Save(client, settings.Preferences, subscription)).Subscribed);

        using var unauthorizedDispatch = await client.PostAsync(DispatchPath, null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedDispatch.StatusCode);
        await SetActivity(daysAgo: 0);
        Assert.Equal(0, (await Dispatch(client)).Sent);
        await SetActivity(daysAgo: 1);

        await using (var db = database.CreateDbContext())
        {
            var approved = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "pilot-greetings.v1.json"));
            await PilotDraftImporter.PublishApprovedAsync(db, approved);
            var attempt = new LessonAttempt
            {
                UserId = await db.Users.Select(x => x.Id).SingleAsync(),
                LessonId = await db.Lessons.Select(x => x.Id).FirstAsync(),
                LessonSnapshotJson = "{}",
                ExerciseCount = 1,
                StartedAtUtc = clock.GetUtcNow(),
                Answers = [new LessonAttemptAnswer
                {
                    ExerciseId = "test",
                    SubmittedPayloadJson = "{}",
                    Explanation = "Spiegazione",
                    ExpectedDisplayAnswer = "Risposta",
                    AnsweredAtUtc = clock.GetUtcNow()
                }]
            };
            db.LessonAttempts.Add(attempt);
            await db.SaveChangesAsync();
            Assert.Equal(0, (await Dispatch(client)).Sent);
        }

        Assert.Empty(delivery.Requests);
    }

    [Fact]
    public async Task A_day_allows_two_distinct_slots_even_with_concurrent_runs_and_a_device_change()
    {
        using var client = app.CreateClient();
        clock.Advance(TimeSpan.FromHours(-6));
        await Register(client);
        await SetActivity(daysAgo: 1);
        var subscription = MakeSubscription();
        var evening = (await client.GetFromJsonAsync<StudyReminderSettings>(Preferences))!.Preferences;
        Assert.True((await Save(client, evening, subscription)).Subscribed);
        Assert.Equal(0, (await Dispatch(client)).Sent);

        var settings = await Save(client, BothSlots);
        Assert.Equal(BothSlots, settings.Preferences);
        Assert.True(settings.Subscribed);
        var midday = await Task.WhenAll(Dispatch(client), Dispatch(client));
        Assert.Equal(1, midday.Sum(batch => batch.Sent));
        Assert.Equal(("aes128gcm", "900"), Assert.Single(delivery.Requests));
        Assert.False((await Save(client, BothSlots with { Enabled = false })).Subscribed);
        Assert.False((await Save(client, BothSlots)).Subscribed);
        Assert.True((await Save(client, BothSlots,
            subscription with { Endpoint = "https://fcm.googleapis.com/fcm/send/test-two" })).Subscribed);
        Assert.Equal(0, (await Dispatch(client)).Sent);

        clock.Advance(TimeSpan.FromHours(6));
        var eveningRuns = await Task.WhenAll(Dispatch(client), Dispatch(client));
        Assert.Equal(1, eveningRuns.Sum(batch => batch.Sent));
        Assert.Equal(0, (await Dispatch(client)).Sent);
        Assert.Equal(2, delivery.Requests.Count);

        clock.Advance(TimeSpan.FromHours(5)); // 00:17 in Rome, but the UTC date has not changed.
        Assert.Equal(0, (await Dispatch(client)).Sent);
        clock.Advance(TimeSpan.FromHours(13));
        await SetActivity(daysAgo: 1);
        Assert.Equal(1, (await Dispatch(client)).Sent);

        clock.Advance(TimeSpan.FromHours(6));
        delivery.Status = HttpStatusCode.Gone;
        Assert.Equal(1, (await Dispatch(client)).Expired);
        var expired = (await client.GetFromJsonAsync<StudyReminderSettings>(Preferences))!;
        Assert.False(expired.Subscribed);
        Assert.Equal(BothSlots, expired.Preferences);
        Assert.True((await Save(client, BothSlots, subscription)).Subscribed);
        Assert.Equal(0, (await Dispatch(client)).Sent);
        Assert.Equal(4, delivery.Requests.Count);
    }

    [Fact]
    public async Task Category_preferences_apply_without_reconnecting_and_duplicates_are_skipped()
    {
        using var client = app.CreateClient();
        clock.Advance(TimeSpan.FromHours(-6));
        await Register(client);
        var practiceOnly = BothSlots with { Streak = false };
        var streakOnly = BothSlots with { Practice = false };
        Assert.False((await Save(client, practiceOnly)).Subscribed);
        Assert.True((await Save(client, practiceOnly, MakeSubscription())).Subscribed);
        await SetActivity(daysAgo: 1);
        Assert.Equal(1, (await Dispatch(client)).Sent);
        clock.Advance(TimeSpan.FromHours(6));
        Assert.Equal(0, (await Dispatch(client)).Sent);

        clock.Advance(TimeSpan.FromDays(1));
        await SetActivity(daysAgo: 3);
        Assert.True((await Save(client, streakOnly)).Subscribed);
        Assert.Equal(0, (await Dispatch(client)).Sent);
        Assert.True((await Save(client, practiceOnly)).Subscribed);
        Assert.Equal(1, (await Dispatch(client)).Sent);

        clock.Advance(TimeSpan.FromDays(1));
        await SetActivity(daysAgo: 3);
        Assert.False((await Save(client, practiceOnly with { Enabled = false })).Subscribed);
        Assert.Equal(0, (await Dispatch(client)).Sent);
        Assert.Equal(2, delivery.Requests.Count);
    }

    [Fact]
    public async Task Preferences_can_be_saved_when_the_push_service_is_off()
    {
        await using var unavailable = app.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["StudyPush:Enabled"] = "false" })));
        using var client = unavailable.CreateClient();
        await Register(client);
        var preferences = BothSlots with { Enabled = false, Evening = false, Streak = false };
        var saved = await Save(client, preferences);
        Assert.False(saved.Available);
        Assert.False(saved.Subscribed);
        Assert.Equal(preferences, (await client.GetFromJsonAsync<StudyReminderSettings>(Preferences))!.Preferences);
    }

    [Theory]
    [InlineData(2026, 12, 9, 1, 18)]
    [InlineData(2027, 6, 9, 2, 17)]
    [InlineData(2027, 3, 28, 1, 17)]
    [InlineData(2027, 10, 31, 2, 18)]
    public void Windows_use_Rome_time_including_days_when_the_offset_changes(
        int year, int month, int day, int midnightOffsetHours, int eveningUtcHour)
    {
        var utc = new DateTimeOffset(year, month, day, eveningUtcHour, 17, 0, TimeSpan.Zero);
        var local = StudyReminderPolicy.LocalTime(utc);
        Assert.Equal(19, local.Hour);
        Assert.Equal(utc.AddMinutes(-17), StudyReminderPolicy.StartOfLocalHour(local));
        Assert.Equal(new DateTimeOffset(year, month, day, 0, 0, 0, TimeSpan.Zero).AddHours(-midnightOffsetHours),
            StudyReminderPolicy.StartOfLocalDay(new DateOnly(year, month, day)));
    }

    private static async Task Register(HttpClient client)
    {
        using var response = await Post(client, "/api/v1/auth/register",
            new RegisterAccountRequest("StudioPush", "Una frase di prova 2026!", true));
        response.EnsureSuccessStatusCode();
    }

    private static async Task<StudyReminderSettings> Save(HttpClient client, StudyReminderPreferences preferences,
        StudyPushSubscription? subscription = null)
    {
        using var response = await Post(client, Preferences, new SetStudyReminderRequest(preferences, subscription));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StudyReminderSettings>())!;
    }

    private static StudyPushSubscription MakeSubscription()
    {
        using var browser = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return new("https://fcm.googleapis.com/fcm/send/test", ExportPublicKey(browser.ExportParameters(false)),
            WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16)));
    }

    private async Task SetActivity(int daysAgo)
    {
        await using var db = database.CreateDbContext();
        var userId = await db.Users.Select(user => user.Id).SingleAsync();
        var streak = await db.UserStreaks.FindAsync(userId);
        if (streak is null)
        {
            streak = new UserStreak { UserId = userId, CurrentStreak = 2 };
            db.UserStreaks.Add(streak);
        }
        streak.LastActivityDateLocal = DateOnly.FromDateTime(StudyReminderPolicy.LocalTime(clock.GetUtcNow()).DateTime)
            .AddDays(-daysAgo);
        await db.SaveChangesAsync();
    }

    private async Task<StudyReminderDispatchResult> Dispatch(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, DispatchPath);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", dispatchToken);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StudyReminderDispatchResult>())!;
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string path, object data)
    {
        var csrf = (await client.GetFromJsonAsync<CsrfResponse>("/api/v1/auth/csrf"))!;
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(data) };
        request.Headers.Add("X-CSRF-TOKEN", csrf.Token);
        return await client.SendAsync(request);
    }

    private static string ExportPublicKey(ECParameters point) =>
        WebEncoders.Base64UrlEncode([4, .. point.Q.X!, .. point.Q.Y!]);

    public async Task DisposeAsync()
    {
        await app.DisposeAsync();
        await database.DeleteTestDatabaseAsync();
        await database.DisposeAsync();
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan elapsed) => now += elapsed;
    }

    private sealed class RecordingPushHandler : HttpMessageHandler
    {
        public ConcurrentQueue<(string Encoding, string Ttl)> Requests { get; } = new();
        public HttpStatusCode Status { get; set; } = HttpStatusCode.Created;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Enqueue((request.Content!.Headers.ContentEncoding.Single(), request.Headers.GetValues("TTL").Single()));
            return Task.FromResult(new HttpResponseMessage(Status) { RequestMessage = request });
        }
    }
}
