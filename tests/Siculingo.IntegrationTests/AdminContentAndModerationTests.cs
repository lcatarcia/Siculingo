using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Siculingo.Api.Features.Accounts;
using Siculingo.Api.Features.Administration;
using Siculingo.Api.Features.Learning;
using Siculingo.Infrastructure.Editorial;

namespace Siculingo.IntegrationTests;

public sealed class AdminContentAndModerationTests : IAsyncLifetime
{
    private const string Password = "Una frase di prova 2026!";
    private static readonly Guid Lesson1Id = Guid.Parse("5a100001-0000-4000-8000-000000000001");

    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2027, 4, 10, 9, 0, 0, TimeSpan.Zero));
    private readonly DatabaseApiFactory factory;
    private PilotDraft pilotDraft = null!;

    public AdminContentAndModerationTests()
    {
        factory = new DatabaseApiFactory(clock);
    }

    public async Task InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.MigrateAsync();
        var approvedJson = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "pilot-greetings.v1.json"));
        pilotDraft = PilotDraft.Parse(approvedJson);
        await PilotDraftImporter.PublishApprovedAsync(db, approvedJson);
    }

    [Fact]
    public async Task Admin_imports_Detti_di_Catania_as_new_drafts_without_publishing_or_overwriting()
    {
        var editorial = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial");
        await using var db = factory.CreateDbContext();
        await PathDraftImporter.ImportAsync(db, await File.ReadAllTextAsync(Path.Combine(editorial, "catania-in-gioco.v1.json")));
        const string route = "/api/v1/admin/path-drafts/detti-di-catania";

        using var editor = Client();
        using var admin = Client();
        await RegisterAsync(editor, "editor_importazione");
        await RegisterAsync(admin, "admin_importazione");
        await GrantRoleViaCliAsync("editor_importazione:Editor");
        await GrantRoleViaCliAsync("admin_importazione:Admin");
        await LoginAsync(editor, "editor_importazione");
        await LoginAsync(admin, "admin_importazione");

        using var forbidden = await PostCsrfAsync(editor, route, new { });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var withoutCsrf = await admin.PostAsync(route, null);
        Assert.Equal(HttpStatusCode.Forbidden, withoutCsrf.StatusCode);
        Assert.Equal(3, await db.LearningUnits.CountAsync());

        using var imported = await PostCsrfAsync(admin, route, new { });
        imported.EnsureSuccessStatusCode();
        Assert.True((await imported.Content.ReadFromJsonAsync<ImportPathDraftsResponse>())!.Imported);

        const string editorNote = "Nota aggiunta dopo la prima importazione.";
        await db.Lessons.Where(lesson => lesson.Title == "Megghiu oggi l'ovu")
            .ExecuteUpdateAsync(update => update.SetProperty(lesson => lesson.ReviewerNotes, editorNote));
        using var repeated = await PostCsrfAsync(admin, route, new { });
        repeated.EnsureSuccessStatusCode();
        Assert.False((await repeated.Content.ReadFromJsonAsync<ImportPathDraftsResponse>())!.Imported);

        var units = await db.LearningUnits.AsNoTracking().Include(unit => unit.Lessons)
            .OrderBy(unit => unit.SortOrder).ToListAsync();
        Assert.Equal(["6 · Parla come un catanese", "7 · Umori e disavventure", "8 · Proverbi tra casa e mercato",
            "9 · Tempo, mare e Muntagna", "10 · Catania nella storia"], units.Skip(3).Select(unit => unit.Title));
        Assert.Equal(editorNote, units[5].Lessons.Single(lesson => lesson.Title == "Megghiu oggi l'ovu").ReviewerNotes);
        foreach (var unit in units.Skip(3))
        {
            Assert.False(unit.IsPublished);
            Assert.Equal(2, unit.Lessons.Count);
            foreach (var lesson in unit.Lessons)
            {
                Assert.False(lesson.IsPublished);
                Assert.Null(lesson.PublishedSnapshotJson);
                var draft = PilotDraft.ParseLesson(lesson.EditorialDraftJson!);
                Assert.Equal(8, draft.Exercises.Count);
                Assert.Equal(4, draft.Exercises.Select(exercise => exercise.GetType()).Distinct().Count());
            }
        }

        using var reader = Client();
        await RegisterAsync(reader, "studente_importazione");
        var path = await reader.GetFromJsonAsync<LearningPathResponse>("/api/v1/learning/path");
        Assert.Single(path!.Courses[0].Sections[0].Units);
        Assert.Single(await db.AdminAuditEntries.Where(entry => entry.ActionType == "path.drafts.imported").ToListAsync());
    }

    private async Task ReseedPilotAsync()
    {
        await using var db = factory.CreateDbContext();
        var approvedJson = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "pilot-greetings.v1.json"));
        Assert.False(await PilotDraftImporter.PublishApprovedAsync(db, approvedJson));
    }

    public async Task DisposeAsync()
    {
        await factory.DeleteTestDatabaseAsync();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Follow_on_units_join_the_path_in_order_only_after_review_and_survive_reseeding()
    {
        var json = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial", "catania-in-gioco.v1.json"));
        await using (var db = factory.CreateDbContext())
        {
            Assert.True(await PathDraftImporter.ImportAsync(db, json));
            Assert.False(await PathDraftImporter.ImportAsync(db, json));
        }

        using var student = Client();
        using var admin = Client();
        await RegisterAsync(student, "studente_indizi");
        await RegisterAsync(admin, "revisore_indizi");
        await GrantRoleViaCliAsync("revisore_indizi:Admin");
        await LoginAsync(admin, "revisore_indizi");

        var path = await student.GetFromJsonAsync<LearningPathResponse>("/api/v1/learning/path");
        Assert.Single(path!.Courses[0].Sections[0].Units);

        var catalog = await admin.GetFromJsonAsync<EditorialCatalogResponse>("/api/v1/admin/catalog");
        var units = catalog!.Courses[0].Sections[0].Units;
        Assert.Equal(["Saluti e presentazioni", "Catania a indizi", "La sfida del quartiere"],
            units.Select(unit => unit.Title));
        foreach (var unit in units.Skip(1))
        {
            Assert.False(unit.IsPublished);
            Assert.Equal(2, unit.Lessons.Count);
            Assert.All(unit.Lessons, lesson => Assert.Equal("draft", lesson.EditorialState));
        }

        var first = units[1].Lessons[0];
        var route = $"/api/v1/admin/lessons/{first.Id}";
        using var denied = await PostCsrfAsync(admin, $"{route}/publish", new { });
        Assert.Equal(HttpStatusCode.Conflict, denied.StatusCode);

        using var submit = await PostCsrfAsync(admin, $"{route}/submit-review", new SubmitReviewRequest("Pronta"));
        submit.EnsureSuccessStatusCode();
        using var review = await PostCsrfAsync(admin, $"{route}/review", new ReviewLessonRequest(true, "Approvata"));
        review.EnsureSuccessStatusCode();
        using var publish = await PostCsrfAsync(admin, $"{route}/publish", new { });
        publish.EnsureSuccessStatusCode();

        await ReseedPilotAsync();
        await using (var db = factory.CreateDbContext())
            Assert.False(await PathDraftImporter.ImportAsync(db, json));

        path = await student.GetFromJsonAsync<LearningPathResponse>("/api/v1/learning/path");
        var publishedUnits = path!.Courses[0].Sections[0].Units;
        Assert.Equal(["Saluti e presentazioni", "Catania a indizi"], publishedUnits.Select(unit => unit.Title));
        Assert.Equal("locked", publishedUnits[1].Status);
        Assert.Equal(1, publishedUnits[1].TotalLessons);
        Assert.Empty(publishedUnits[1].Lessons);

        using var locked = await PostCsrfAsync(student, $"/api/v1/learning/lessons/{first.Id}/attempts",
            new StartLessonAttemptRequest());
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);

        foreach (var lesson in pilotDraft.Lessons)
        {
            using var started = await PostCsrfAsync(student, $"/api/v1/learning/lessons/{lesson.Id}/attempts",
                new StartLessonAttemptRequest());
            started.EnsureSuccessStatusCode();
            var attempt = await started.Content.ReadFromJsonAsync<LessonAttemptResponse>();
            foreach (var exercise in lesson.Exercises)
            {
                using var answered = await PostCsrfAsync(student, $"/api/v1/learning/attempts/{attempt!.AttemptId}/answers",
                    new SubmitExerciseAnswerRequest(exercise.Id, BuildCorrectAnswer(exercise)));
                answered.EnsureSuccessStatusCode();
            }
            using var completed = await PostCsrfAsync(student, $"/api/v1/learning/attempts/{attempt!.AttemptId}/complete", new { });
            completed.EnsureSuccessStatusCode();
        }

        path = await student.GetFromJsonAsync<LearningPathResponse>("/api/v1/learning/path");
        publishedUnits = path!.Courses[0].Sections[0].Units;
        Assert.Equal("completed", publishedUnits[0].Status);
        Assert.Equal(5, publishedUnits[0].CompletedLessons);
        Assert.Equal(pilotDraft.Lessons.Select(lesson => lesson.Id), publishedUnits[0].Lessons.Select(lesson => lesson.Id));
        Assert.All(publishedUnits[0].Lessons, lesson => Assert.Equal("completed", lesson.Status));
        Assert.Equal("current", publishedUnits[1].Status);
        Assert.Equal("available", Assert.Single(publishedUnits[1].Lessons).Status);
        using var replayed = await PostCsrfAsync(student, $"/api/v1/learning/lessons/{Lesson1Id}/attempts",
            new StartLessonAttemptRequest());
        replayed.EnsureSuccessStatusCode();
        var replay = await replayed.Content.ReadFromJsonAsync<LessonAttemptResponse>();
        Assert.True(replay!.IsPractice);
        Assert.Equal(8, replay.TotalExercises);

        using var unlocked = await PostCsrfAsync(student, $"/api/v1/learning/lessons/{first.Id}/attempts",
            new StartLessonAttemptRequest(ReplaceActive: true));
        unlocked.EnsureSuccessStatusCode();
        var next = await unlocked.Content.ReadFromJsonAsync<LessonAttemptResponse>();
        Assert.False(next!.IsPractice);
        Assert.Equal(8, next.TotalExercises);
    }

    [Fact]
    public async Task Voci_di_Catania_appends_a_complete_draft_sequence_after_the_previous_units()
    {
        var editorial = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial");
        await using var db = factory.CreateDbContext();
        await PathDraftImporter.ImportAsync(db, await File.ReadAllTextAsync(Path.Combine(editorial, "catania-in-gioco.v1.json")));
        var bundle = await File.ReadAllTextAsync(Path.Combine(editorial, "voci-di-catania.v1.json"));
        Assert.True(await PathDraftImporter.ImportAsync(db, bundle));
        Assert.False(await PathDraftImporter.ImportAsync(db, bundle));

        var units = await db.LearningUnits.AsNoTracking().Include(unit => unit.Lessons)
            .OrderBy(unit => unit.SortOrder).ToListAsync();
        Assert.Equal(["Saluti e presentazioni", "Catania a indizi", "La sfida del quartiere",
            "1 · Fai la spesa", "2 · Orientati nella folla", "3 · Scegli il detto giusto",
            "4 · Riconosci le voci", "5 · Improvvisa e racconta"], units.Select(unit => unit.Title));
        foreach (var unit in units.Skip(3))
        {
            Assert.False(unit.IsPublished);
            Assert.Equal(2, unit.Lessons.Count);
            foreach (var lesson in unit.Lessons)
            {
                Assert.Null(lesson.PublishedSnapshotJson);
                var draft = PilotDraft.ParseLesson(lesson.EditorialDraftJson!);
                Assert.Equal(8, draft.Exercises.Count);
                Assert.Equal(4, draft.Exercises.Select(exercise => exercise.GetType()).Distinct().Count());
            }
        }
    }

    [Fact]
    public async Task Role_boundaries_separate_students_editors_and_admins_and_cli_bootstrap_is_idempotent()
    {
        using var studentClient = Client();
        using var editorClient = Client();
        using var adminClient = Client();

        await RegisterAsync(studentClient, "studente_base");
        await RegisterAsync(editorClient, "redattore_ct");
        await RegisterAsync(adminClient, "revisore_admin");

        // Student cannot access any admin endpoint
        using var studentDenied = await studentClient.GetAsync("/api/v1/admin/overview");
        Assert.Equal(HttpStatusCode.Forbidden, studentDenied.StatusCode);

        // Bootstrap Editor and Admin via CLI service method (idempotent when run twice)
        await GrantRoleViaCliAsync("redattore_ct:Editor");
        await GrantRoleViaCliAsync("revisore_admin:Admin");
        await GrantRoleViaCliAsync("revisore_admin:Admin");

        // Re-login so auth cookies pick up updated role claims after security-stamp bump
        var editorAccount = await LoginAsync(editorClient, "redattore_ct");
        var adminAccount = await LoginAsync(adminClient, "revisore_admin");
        Assert.Contains("Editor", editorAccount.Roles!);
        Assert.Contains("Admin", adminAccount.Roles!);

        // Editor can read overview/catalog and create drafts + lexemes, but gets 403 on reviewer/admin actions
        var editorOverview = await editorClient.GetFromJsonAsync<AdminOverviewResponse>("/api/v1/admin/overview");
        Assert.NotNull(editorOverview);
        Assert.Equal("editor", editorOverview.AccessLevel);

        var editorCatalog = await editorClient.GetFromJsonAsync<EditorialCatalogResponse>("/api/v1/admin/catalog");
        Assert.NotNull(editorCatalog);
        var targetUnitId = editorCatalog.Courses[0].Sections[0].Units[0].Id;
        var proverbsJson = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial", "06-proverbi.json"));
        var proverbs = PilotDraft.ParseLesson(proverbsJson);

        using var createdDraftResp = await PostCsrfAsync(
            editorClient,
            $"/api/v1/admin/units/{targetUnitId}/lessons",
            new CreateLessonDraftRequest(proverbs.Title, proverbs.Objective, proverbs.ReviewNote, proverbsJson));
        createdDraftResp.EnsureSuccessStatusCode();
        var createdLesson = await createdDraftResp.Content.ReadFromJsonAsync<EditorialLessonSummaryDto>();
        Assert.NotNull(createdLesson);
        Assert.False(createdLesson.IsPublished);
        Assert.Equal("draft", createdLesson.EditorialState);
        Assert.Equal(6, createdLesson.SortOrder);

        using var editorReviewDenied = await PostCsrfAsync(
            editorClient,
            $"/api/v1/admin/lessons/{createdLesson.Id}/review",
            new ReviewLessonRequest(true, "Tentativo non autorizzato"));
        Assert.Equal(HttpStatusCode.Forbidden, editorReviewDenied.StatusCode);

        using var editorPublishDenied = await PostCsrfAsync(
            editorClient,
            $"/api/v1/admin/lessons/{createdLesson.Id}/publish",
            new { });
        Assert.Equal(HttpStatusCode.Forbidden, editorPublishDenied.StatusCode);

        using var editorUsersDenied = await editorClient.GetAsync("/api/v1/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, editorUsersDenied.StatusCode);

        using var editorReportsAllowed = await editorClient.GetAsync("/api/v1/admin/reports");
        Assert.Equal(HttpStatusCode.OK, editorReportsAllowed.StatusCode);

        // Admin cannot publish before linguistic approval either (409 Conflict)
        using var unapprovedPublish = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/lessons/{createdLesson.Id}/publish",
            new { });
        Assert.Equal(HttpStatusCode.Conflict, unapprovedPublish.StatusCode);

        // Editor submits for review -> Admin approves -> Admin publishes
        using var submitResp = await PostCsrfAsync(
            editorClient,
            $"/api/v1/admin/lessons/{createdLesson.Id}/submit-review",
            new SubmitReviewRequest("Pronta per controllo linguistico"));
        submitResp.EnsureSuccessStatusCode();

        using var approveResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/lessons/{createdLesson.Id}/review",
            new ReviewLessonRequest(true, "Approvata dal revisore"));
        approveResp.EnsureSuccessStatusCode();

        using var publishResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/lessons/{createdLesson.Id}/publish",
            new { });
        publishResp.EnsureSuccessStatusCode();
        var publishedSummary = await publishResp.Content.ReadFromJsonAsync<EditorialLessonSummaryDto>();
        Assert.NotNull(publishedSummary);
        Assert.True(publishedSummary.IsPublished);
        Assert.Equal("approved", publishedSummary.EditorialState);

        await ReseedPilotAsync();
        using var publishedDetail = await adminClient.GetAsync($"/api/v1/admin/lessons/{createdLesson.Id}");
        publishedDetail.EnsureSuccessStatusCode();
        Assert.True((await publishedDetail.Content.ReadFromJsonAsync<EditorialLessonDetailResponse>())!.Metadata.IsPublished);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Published_pronunciation_steps_resume_in_order_and_use_configured_grading(bool experimental)
    {
        var audioDirectory = Directory.CreateTempSubdirectory("siculingo-reference-");
        try
        {
            await VerifyPronunciationWithReferenceAudio(audioDirectory.FullName, experimental);
        }
        finally
        {
            audioDirectory.Delete(recursive: true);
        }
    }

    private async Task VerifyPronunciationWithReferenceAudio(string audioDirectory, bool experimental)
    {
        byte[] referenceBytes = [73, 68, 51, 4, 0, 0, 0, 0, 0, 0];
        await File.WriteAllBytesAsync(Path.Combine(audioDirectory, "CAT-02.mp3"), referenceBytes);
        static double[][] CreateFeatures(double scale) => Enumerable.Range(0, 8)
            .Select(i => Enumerable.Repeat(i % 2 == 0 ? scale : -scale, 12).ToArray()).ToArray();
        var featurePath = Path.Combine(audioDirectory, "features.json");
        await File.WriteAllTextAsync(featurePath, System.Text.Json.JsonSerializer.Serialize(
            Enumerable.Range(1, 12).ToDictionary(i => $"CAT-{i:00}", i => CreateFeatures(i))));
        await using var audioFactory = new DatabaseApiFactory(clock,
            extraConfiguration: new Dictionary<string, string?> {
                ["Pronunciation:ReferenceDirectory"] = audioDirectory,
                ["Pronunciation:FeatureFile"] = featurePath,
                ["Pronunciation:ExperimentalScoringEnabled"] = experimental.ToString(),
                ["Hearts:ConsumptionEnabled"] = "true"
            },
            existingConnectionString: factory.ConnectionString);
        var drafts = new[] { await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "legacy-pronunciation-lesson.json")) };
        foreach (var draft in drafts.Select(PilotDraft.ParseLesson))
        {
            Assert.Equal(12, draft.Exercises.Count);
            Assert.Equal(new[] { 2, 5, 8, 10 }, draft.Exercises
                .Select((exercise, index) => (exercise, index))
                .Where(item => item.exercise is PronunciationDraft).Select(item => item.index));
        }

        using var admin = Client(audioFactory);
        using var student = Client(audioFactory);
        using var anonymous = Client(audioFactory);
        await RegisterAsync(admin, "admin_pronuncia");
        await GrantRoleViaCliAsync("admin_pronuncia:Admin");
        await LoginAsync(admin, "admin_pronuncia");
        await RegisterAsync(student, "alunno_pronuncia");
        var adminUrl = $"/api/v1/admin/lessons/{Lesson1Id}";
        using var saved = await PostCsrfAsync(admin, $"{adminUrl}/draft", new SaveLessonDraftRequest(drafts[0], "", ""));
        saved.EnsureSuccessStatusCode();
        using var approved = await PostCsrfAsync(admin, $"{adminUrl}/review", new ReviewLessonRequest(true, "Approvato per la prova"));
        approved.EnsureSuccessStatusCode();
        using var published = await PostCsrfAsync(admin, $"{adminUrl}/publish", new { });
        published.EnsureSuccessStatusCode();

        using var started = await PostCsrfAsync(student, $"/api/v1/learning/lessons/{Lesson1Id}/attempts", new StartLessonAttemptRequest());
        started.EnsureSuccessStatusCode();
        var attempt = (await started.Content.ReadFromJsonAsync<LessonAttemptResponse>())!;
        var draftLesson = PilotDraft.ParseLesson(drafts[0]);
        var attemptUrl = $"/api/v1/learning/attempts/{attempt.AttemptId}";
        var oralStep = Assert.IsType<StudentPronunciationExercise>(attempt.Exercises[2]);
        Assert.Equal("Talè!", oralStep.Phrase);
        Assert.Equal(experimental, oralStep.ExperimentalScoring);
        Assert.False((await started.Content.ReadAsStringAsync()).Contains("correctOptionIndex", StringComparison.OrdinalIgnoreCase));
        var referenceUrl = $"{attemptUrl}/exercises/{attempt.Exercises[5].Id}/reference-audio";
        using var notSignedIn = await anonymous.GetAsync(referenceUrl);
        Assert.Equal(HttpStatusCode.Unauthorized, notSignedIn.StatusCode);
        using var notAnswered = await student.GetAsync(referenceUrl);
        Assert.Equal(HttpStatusCode.NotFound, notAnswered.StatusCode);

        async Task<ExerciseSubmissionResponse> Submit(string id, SubmittedExerciseAnswer answer)
        {
            using var response = await PostCsrfAsync(student, $"{attemptUrl}/answers", new SubmitExerciseAnswerRequest(id, answer));
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<ExerciseSubmissionResponse>())!;
        }

        using var tooEarly = await PostCsrfAsync(student, $"{attemptUrl}/answers",
            new SubmitExerciseAnswerRequest(oralStep.Id, new PronunciationOralSubmission()));
        Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);

        ExerciseSubmissionResponse? oral = null;
        foreach (var exercise in draftLesson.Exercises)
        {
            if (exercise is not PronunciationDraft pronunciation)
            {
                await Submit(exercise.Id, BuildCorrectAnswer(exercise));
                continue;
            }
            if (oral is null)
            {
                using var invalid = await PostCsrfAsync(student, $"{attemptUrl}/answers",
                    new SubmitExerciseAnswerRequest(exercise.Id, new PronunciationWrittenSubmission(-1)));
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
                if (experimental)
                {
                    using var uncertain = await PostCsrfAsync(student, $"{attemptUrl}/answers",
                        new SubmitExerciseAnswerRequest(exercise.Id, new PronunciationOralSubmission(CreateFeatures(20))));
                    Assert.Equal(HttpStatusCode.UnprocessableEntity, uncertain.StatusCode);
                    var unchanged = (await student.GetFromJsonAsync<LessonAttemptResponse>(attemptUrl))!;
                    Assert.Equal(2, unchanged.CurrentStepIndex);
                    Assert.Equal(attempt.Hearts.CurrentHearts, unchanged.Hearts.CurrentHearts);
                }
                var matching = new PronunciationOralSubmission(experimental ? CreateFeatures(1) : null);
                oral = await Submit(exercise.Id, matching);
                bool? expected = experimental ? true : null;
                Assert.Equal(expected, oral.IsCorrect);
                Assert.False(oral.HeartConsumed);
                var resumed = (await student.GetFromJsonAsync<LessonAttemptResponse>(attemptUrl))!;
                Assert.Equal(3, resumed.CurrentStepIndex);
                Assert.Equal(expected, resumed.RecordedAnswers[2].IsCorrect);
                Assert.Equal(expected, (await Submit(exercise.Id, matching)).IsCorrect);
            }
            else if (exercise.Id == attempt.Exercises[5].Id)
            {
                SubmittedExerciseAnswer wrong = experimental
                    ? new PronunciationOralSubmission(CreateFeatures(1))
                    : new PronunciationWrittenSubmission((pronunciation.CorrectOptionIndex + 1) % pronunciation.WrittenOptions.Count);
                var incorrect = await Submit(exercise.Id, wrong);
                Assert.False(incorrect.IsCorrect);
                Assert.True(incorrect.HeartConsumed);
                Assert.False((await Submit(exercise.Id, wrong)).HeartConsumed);
                using var foreignAttempt = await admin.GetAsync(referenceUrl);
                Assert.Equal(HttpStatusCode.NotFound, foreignAttempt.StatusCode);
                using var audioRequest = new HttpRequestMessage(HttpMethod.Get, referenceUrl);
                audioRequest.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 2);
                using var audio = await student.SendAsync(audioRequest);
                Assert.Equal(HttpStatusCode.PartialContent, audio.StatusCode);
                Assert.Equal("audio/mpeg", audio.Content.Headers.ContentType?.MediaType);
                Assert.True(audio.Headers.CacheControl?.NoStore);
                Assert.Equal(referenceBytes[..3], await audio.Content.ReadAsByteArrayAsync());
            }
            else
            {
                var written = await Submit(exercise.Id, new PronunciationWrittenSubmission(pronunciation.CorrectOptionIndex));
                Assert.True(written.IsCorrect);
            }
        }
        using var finished = await PostCsrfAsync(student, $"{attemptUrl}/complete", new { });
        finished.EnsureSuccessStatusCode();
        var completion = (await finished.Content.ReadFromJsonAsync<LessonCompletionResponse>())!;
        Assert.Equal(12, completion.TotalExercises);
        Assert.Equal(experimental ? 12 : 11, completion.GradedAnswers);
        Assert.Equal(experimental ? 11 : 10, completion.CorrectAnswers);
        Assert.Equal(experimental ? 92 : 91, completion.AccuracyPercent);
        Assert.Contains(completion.Rewards.XpBreakdown, reward =>
            reward.Amount == (experimental ? 22 : 20) && reward.EventCode == "correctExercises");
        await using var db = factory.CreateDbContext();
        var storedPayload = await db.LessonAttemptAnswers.Where(answer =>
            answer.LessonAttemptId == attempt.AttemptId && answer.ExerciseId == oralStep.Id)
            .Select(answer => answer.SubmittedPayloadJson).SingleAsync();
        var stored = System.Text.Json.JsonSerializer.Deserialize<SubmittedExerciseAnswer>(storedPayload, PilotDraft.JsonOptions);
        Assert.Null(Assert.IsType<PronunciationOralSubmission>(stored).Features);
    }

    [Fact]
    public async Task Audio_lessons_serve_audio_before_answering_and_grade_dictation_and_context()
    {
        var audioDirectory = Directory.CreateTempSubdirectory("siculingo-audio-");
        try
        {
            byte[] audioBytes = [73, 68, 51, 4, 0, 0, 0, 0, 0, 0];
            await File.WriteAllBytesAsync(Path.Combine(audioDirectory.FullName, "CAT-01.mp3"), audioBytes);
            await using var audioFactory = new DatabaseApiFactory(clock,
                extraConfiguration: new Dictionary<string, string?> { ["Pronunciation:ReferenceDirectory"] = audioDirectory.FullName },
                existingConnectionString: factory.ConnectionString);
            var lessonJson = await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "Fixtures", "Editorial", "01-saluti-in-giro.json"));
            var lesson = PilotDraft.ParseLesson(lessonJson);

            using var admin = Client(audioFactory);
            using var student = Client(audioFactory);
            using var other = Client(audioFactory);
            using var anonymous = Client(audioFactory);
            await RegisterAsync(admin, "admin_ascolto");
            await GrantRoleViaCliAsync("admin_ascolto:Admin");
            await LoginAsync(admin, "admin_ascolto");
            await RegisterAsync(student, "alunno_ascolto");
            await RegisterAsync(other, "altro_ascolto");
            var adminUrl = $"/api/v1/admin/lessons/{Lesson1Id}";
            using var saved = await PostCsrfAsync(admin, $"{adminUrl}/draft", new SaveLessonDraftRequest(lessonJson, "", ""));
            saved.EnsureSuccessStatusCode();
            using var approved = await PostCsrfAsync(admin, $"{adminUrl}/review", new ReviewLessonRequest(true, "Approvato per la prova"));
            approved.EnsureSuccessStatusCode();
            using var published = await PostCsrfAsync(admin, $"{adminUrl}/publish", new { });
            published.EnsureSuccessStatusCode();

            using var started = await PostCsrfAsync(student, $"/api/v1/learning/lessons/{Lesson1Id}/attempts", new StartLessonAttemptRequest());
            started.EnsureSuccessStatusCode();
            var rawAttempt = await started.Content.ReadAsStringAsync();
            Assert.DoesNotContain("correctOptionIndex", rawAttempt, StringComparison.OrdinalIgnoreCase);
            var attempt = (await started.Content.ReadFromJsonAsync<LessonAttemptResponse>())!;
            var attemptUrl = $"/api/v1/learning/attempts/{attempt.AttemptId}";
            Assert.Equal(lesson.Exercises.Count, attempt.Exercises.Count);

            var firstDictation = Assert.IsType<StudentDictationExercise>(attempt.Exercises[0]);
            Assert.Equal("Guarda!", firstDictation.Meaning);
            Assert.Contains("Talè!", firstDictation.Tiles);
            Assert.False(System.Text.Json.JsonSerializer.Serialize(firstDictation, PilotDraft.JsonOptions)
                .Contains("phrase", StringComparison.OrdinalIgnoreCase));

            var audioUrl = $"{attemptUrl}/exercises/{firstDictation.Id}/audio";
            using var notSignedIn = await anonymous.GetAsync(audioUrl);
            Assert.Equal(HttpStatusCode.Unauthorized, notSignedIn.StatusCode);
            using var foreign = await other.GetAsync(audioUrl);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            using var rangeRequest = new HttpRequestMessage(HttpMethod.Get, audioUrl);
            rangeRequest.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 2);
            using var audio = await student.SendAsync(rangeRequest);
            Assert.Equal(HttpStatusCode.PartialContent, audio.StatusCode);
            Assert.Equal("audio/mpeg", audio.Content.Headers.ContentType?.MediaType);
            Assert.True(audio.Headers.CacheControl?.NoStore);
            Assert.Equal(audioBytes[..3], await audio.Content.ReadAsByteArrayAsync());
            using var missingFile = await student.GetAsync($"{attemptUrl}/exercises/{attempt.Exercises[1].Id}/audio");
            Assert.Equal(HttpStatusCode.NotFound, missingFile.StatusCode);

            async Task<ExerciseSubmissionResponse> Submit(string id, SubmittedExerciseAnswer answer)
            {
                using var response = await PostCsrfAsync(student, $"{attemptUrl}/answers", new SubmitExerciseAnswerRequest(id, answer));
                response.EnsureSuccessStatusCode();
                return (await response.Content.ReadFromJsonAsync<ExerciseSubmissionResponse>())!;
            }

            using var empty = await PostCsrfAsync(student, $"{attemptUrl}/answers",
                new SubmitExerciseAnswerRequest(firstDictation.Id, new DictationTextSubmission("  ")));
            Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
            using var foreignTile = await PostCsrfAsync(student, $"{attemptUrl}/answers",
                new SubmitExerciseAnswerRequest(firstDictation.Id, new DictationWrittenSubmission(["assente"])));
            Assert.Equal(HttpStatusCode.BadRequest, foreignTile.StatusCode);

            Assert.True((await Submit(firstDictation.Id, new DictationTextSubmission("tale"))).IsCorrect);
            var secondDraft = Assert.IsType<DictationDraft>(lesson.Exercises[1]);
            Assert.True((await Submit(secondDraft.Id, new DictationWrittenSubmission(secondDraft.AnswerWords))).IsCorrect);
            var context = Assert.IsType<AudioContextDraft>(lesson.Exercises[2]);
            var wrongContext = await Submit(context.Id, new AudioContextAnswerSubmission((context.CorrectOptionIndex + 1) % context.Options.Count));
            Assert.False(wrongContext.IsCorrect);
            foreach (var exercise in lesson.Exercises.Skip(3))
            {
                var answer = exercise switch
                {
                    DictationDraft dictation => (SubmittedExerciseAnswer)new DictationTextSubmission(dictation.Phrase),
                    AudioContextDraft audioContext => new AudioContextAnswerSubmission(audioContext.CorrectOptionIndex),
                    _ => throw new InvalidOperationException()
                };
                Assert.True((await Submit(exercise.Id, answer)).IsCorrect);
            }
            using var finished = await PostCsrfAsync(student, $"{attemptUrl}/complete", new { });
            finished.EnsureSuccessStatusCode();
        }
        finally
        {
            audioDirectory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Editing_and_republishing_lesson_never_mutates_active_student_attempt_snapshot()
    {
        using var studentClient = Client();
        using var adminClient = Client();

        await RegisterAsync(studentClient, "studente_in_corso");
        await RegisterAsync(adminClient, "admin_catalogo");
        await GrantRoleViaCliAsync("admin_catalogo:Admin");
        await LoginAsync(adminClient, "admin_catalogo");

        // Student starts Lesson 1 and answers exercise 1
        using var startResp = await PostCsrfAsync(
            studentClient,
            $"/api/v1/learning/lessons/{Lesson1Id}/attempts",
            new StartLessonAttemptRequest(false));
        startResp.EnsureSuccessStatusCode();
        var initialAttempt = await startResp.Content.ReadFromJsonAsync<LessonAttemptResponse>();
        Assert.NotNull(initialAttempt);
        var originalTitle = initialAttempt.LessonTitle;

        var lesson1Draft = pilotDraft.Lessons.Single(l => l.Id == Lesson1Id);
        var firstAnswer = BuildCorrectAnswer(lesson1Draft.Exercises[0]);
        using var step1Resp = await PostCsrfAsync(
            studentClient,
            $"/api/v1/learning/attempts/{initialAttempt.AttemptId}/answers",
            new SubmitExerciseAnswerRequest(lesson1Draft.Exercises[0].Id, firstAnswer));
        step1Resp.EnsureSuccessStatusCode();

        // Admin edits Lesson 1 draft title & objective -> resets editorialState to draft while live lesson stays untouched
        var detail = await adminClient.GetFromJsonAsync<EditorialLessonDetailResponse>($"/api/v1/admin/lessons/{Lesson1Id}");
        Assert.NotNull(detail);
        Assert.NotNull(detail.Draft);

        var updatedDraft = detail.Draft with
        {
            Title = "Primi saluti a Catania (edizione rivista)",
            Objective = "Salutare con naturalezza catanese (versione aggiornata)"
        };
        var updatedJson = PilotDraftImporter.SerializeLesson(updatedDraft);

        using var saveDraftResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/lessons/{Lesson1Id}/draft",
            new SaveLessonDraftRequest(updatedJson, "mbare / 'mbare", "Revisione interna"));
        saveDraftResp.EnsureSuccessStatusCode();
        var afterSave = await saveDraftResp.Content.ReadFromJsonAsync<EditorialLessonDetailResponse>();
        Assert.NotNull(afterSave);
        Assert.Equal("draft", afterSave.Metadata.EditorialState);
        Assert.True(afterSave.Metadata.HasUnpublishedChanges);
        Assert.Equal(originalTitle, afterSave.Metadata.PublishedOrCurrentTitle);

        await ReseedPilotAsync();
        var preserved = await adminClient.GetFromJsonAsync<EditorialLessonDetailResponse>($"/api/v1/admin/lessons/{Lesson1Id}");
        Assert.Equal(updatedDraft.Title, preserved!.Draft!.Title);
        Assert.Equal("draft", preserved.Metadata.EditorialState);

        // Republishing before re-approval is rejected with 409
        using var blockedRepublish = await PostCsrfAsync(adminClient, $"/api/v1/admin/lessons/{Lesson1Id}/publish", new { });
        Assert.Equal(HttpStatusCode.Conflict, blockedRepublish.StatusCode);

        // Re-approve and republish Lesson 1
        using var reapprove = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/lessons/{Lesson1Id}/review",
            new ReviewLessonRequest(true, "Nuovo titolo approvato"));
        reapprove.EnsureSuccessStatusCode();

        using var republish = await PostCsrfAsync(adminClient, $"/api/v1/admin/lessons/{Lesson1Id}/publish", new { });
        republish.EnsureSuccessStatusCode();

        // Student's in-progress attempt STILL retains its original immutable snapshot and completes cleanly
        var resumedAttempt = await studentClient.GetFromJsonAsync<LessonAttemptResponse>(
            $"/api/v1/learning/attempts/{initialAttempt.AttemptId}");
        Assert.NotNull(resumedAttempt);
        Assert.Equal(originalTitle, resumedAttempt.LessonTitle);

        for (var i = 1; i < lesson1Draft.Exercises.Count; i++)
        {
            var ex = lesson1Draft.Exercises[i];
            using var ansResp = await PostCsrfAsync(
                studentClient,
                $"/api/v1/learning/attempts/{initialAttempt.AttemptId}/answers",
                new SubmitExerciseAnswerRequest(ex.Id, BuildCorrectAnswer(ex)));
            ansResp.EnsureSuccessStatusCode();
        }

        using var completeResp = await PostCsrfAsync(
            studentClient,
            $"/api/v1/learning/attempts/{initialAttempt.AttemptId}/complete",
            new { });
        completeResp.EnsureSuccessStatusCode();
        var completion = await completeResp.Content.ReadFromJsonAsync<LessonCompletionResponse>();
        Assert.NotNull(completion);
        Assert.Equal(originalTitle, completion.LessonTitle);
        Assert.Equal(100, completion.AccuracyPercent);

        // Meanwhile, the learning path now reflects the newly published title for future attempts
        var path = await studentClient.GetFromJsonAsync<LearningPathResponse>("/api/v1/learning/path");
        Assert.NotNull(path);
        var pathLesson1 = path.Courses[0].Sections[0].Units[0].Lessons.Single(l => l.Id == Lesson1Id);
        Assert.Equal("Primi saluti a Catania (edizione rivista)", pathLesson1.Title);
    }

    [Fact]
    public async Task Lexicon_reports_user_suspension_and_audit_trail_work_end_to_end()
    {
        using var studentClient = Client();
        using var adminClient = Client();

        var studentReg = await RegisterAsync(studentClient, "utente_segnalatore");
        var adminReg = await RegisterAsync(adminClient, "admin_moderatore");
        await GrantRoleViaCliAsync("admin_moderatore:Admin");
        await LoginAsync(adminClient, "admin_moderatore");

        // Student reports an exercise issue
        using var reportResp = await PostCsrfAsync(
            studentClient,
            "/api/v1/reports/exercises",
            new CreateExerciseReportRequest(Lesson1Id, "l1-01", "variante", "Si sente spesso anche la grafia 'mbare con apostrofo."));
        reportResp.EnsureSuccessStatusCode();
        var createdReport = await reportResp.Content.ReadFromJsonAsync<ReportCreatedResponse>();
        Assert.NotNull(createdReport);
        Assert.Equal("open", createdReport.Status);

        // Admin creates and approves a catanese lexicon entry
        using var lexemeResp = await PostCsrfAsync(
            adminClient,
            "/api/v1/admin/lexemes",
            new UpsertLinguisticLexemeRequest(
                null,
                "Mbare",
                "Amico, compare",
                "Appellativo caloroso usato nel parlato quotidiano catanese.",
                "colloquiale",
                "'mbare, cumpà",
                "Uso urbano di Catania",
                true));
        lexemeResp.EnsureSuccessStatusCode();
        var lexeme = await lexemeResp.Content.ReadFromJsonAsync<LinguisticLexemeDto>();
        Assert.NotNull(lexeme);
        Assert.Equal("inReview", lexeme.ReviewState);

        using var approveLexemeResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/lexemes/{lexeme.Id}/review",
            new ReviewLexemeRequest(true, "Grafia e varianti confermate"));
        approveLexemeResp.EnsureSuccessStatusCode();

        // Admin resolves the student report
        using var resolveResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/reports/{createdReport.ReportId}/resolve",
            new ResolveUserReportRequest("resolved", "Variante registrata nell'archivio lessicale."));
        resolveResp.EnsureSuccessStatusCode();

        // Self-protection: Admin cannot suspend themselves or strip their own Admin role
        using var selfSuspend = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/users/{adminReg.Account.Id}/suspension",
            new SetUserSuspensionRequest(true, "Auto-blocco"));
        Assert.Equal(HttpStatusCode.Conflict, selfSuspend.StatusCode);

        using var selfDemote = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/users/{adminReg.Account.Id}/roles",
            new UpdateUserRoleRequest("Admin", false));
        Assert.Equal(HttpStatusCode.Conflict, selfDemote.StatusCode);

        // Suspending the student immediately invalidates their active cookie (401) and blocks login (403)
        using var suspendResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/users/{studentReg.Account.Id}/suspension",
            new SetUserSuspensionRequest(true, "Abuso segnalazioni ripetute"));
        suspendResp.EnsureSuccessStatusCode();

        using var studentMeAfterSuspend = await studentClient.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, studentMeAfterSuspend.StatusCode);

        using var blockedLogin = await PostAuthAsync(studentClient, "login", new CredentialsRequest("utente_segnalatore", Password));
        Assert.Equal(HttpStatusCode.Forbidden, blockedLogin.StatusCode);

        // Reinstating allows login again
        using var reinstateResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/users/{studentReg.Account.Id}/suspension",
            new SetUserSuspensionRequest(false, null));
        reinstateResp.EnsureSuccessStatusCode();

        var reinstatedAccount = await LoginAsync(studentClient, "utente_segnalatore");
        Assert.Equal("utente_segnalatore", reinstatedAccount.Username);

        // Verify audit log recorded key administrative operations
        var audit = await adminClient.GetFromJsonAsync<AdminAuditListResponse>("/api/v1/admin/audit");
        Assert.NotNull(audit);
        Assert.Contains(audit.Items, item => item.ActionType == "lexeme.approved");
        Assert.Contains(audit.Items, item => item.ActionType == "report.resolved");
        Assert.Contains(audit.Items, item => item.ActionType == "user.suspended");
        Assert.Contains(audit.Items, item => item.ActionType == "user.reinstated");
    }

    [Fact]
    public async Task Reporter_sees_handled_report_with_note_and_can_acknowledge_it()
    {
        using var studentClient = Client();
        using var otherClient = Client();
        using var adminClient = Client();

        await RegisterAsync(studentClient, "segnalatore_feedback");
        await RegisterAsync(otherClient, "altro_utente_feedback");
        await RegisterAsync(adminClient, "admin_feedback");
        await GrantRoleViaCliAsync("admin_feedback:Admin");
        await LoginAsync(adminClient, "admin_feedback");

        string exerciseId;
        await using (var db = factory.CreateDbContext())
        {
            var snapshot = await db.Lessons.AsNoTracking().Where(lesson => lesson.Id == Lesson1Id)
                .Select(lesson => lesson.PublishedSnapshotJson ?? lesson.EditorialDraftJson).SingleAsync();
            exerciseId = PilotDraft.ParseLesson(snapshot!).Exercises[0].Id;
        }

        using var reportResp = await PostCsrfAsync(
            studentClient,
            "/api/v1/reports/exercises",
            new CreateExerciseReportRequest(Lesson1Id, exerciseId, "variante", "Talè si usa come esclamazione, Talìa per guardare."));
        reportResp.EnsureSuccessStatusCode();
        var created = await reportResp.Content.ReadFromJsonAsync<ReportCreatedResponse>();
        Assert.NotNull(created);

        var adminList = await adminClient.GetFromJsonAsync<AdminReportListResponse>("/api/v1/admin/reports?status=open");
        var listed = Assert.Single(adminList!.Items, item => item.Id == created.ReportId);
        Assert.False(string.IsNullOrWhiteSpace(listed.TargetExercise?.Prompt));

        var beforeResolve = await studentClient.GetFromJsonAsync<MyReportListResponse>("/api/v1/reports/mine");
        Assert.False(Assert.Single(beforeResolve!.Items).NeedsAcknowledgement);

        using var resolveResp = await PostCsrfAsync(
            adminClient,
            $"/api/v1/admin/reports/{created.ReportId}/resolve",
            new ResolveUserReportRequest("resolved", "Abbiamo distinto Talè e Talìa."));
        resolveResp.EnsureSuccessStatusCode();

        var afterResolve = await studentClient.GetFromJsonAsync<MyReportListResponse>("/api/v1/reports/mine");
        var mine = Assert.Single(afterResolve!.Items);
        Assert.True(mine.NeedsAcknowledgement);
        Assert.Equal("Abbiamo distinto Talè e Talìa.", mine.ResolutionNote);

        var otherList = await otherClient.GetFromJsonAsync<MyReportListResponse>("/api/v1/reports/mine");
        Assert.Empty(otherList!.Items);

        using var foreignAck = await PostCsrfAsync(otherClient, "/api/v1/reports/mine/acknowledge", new AcknowledgeReportsRequest([created.ReportId]));
        Assert.Equal(HttpStatusCode.NoContent, foreignAck.StatusCode);
        var stillPending = await studentClient.GetFromJsonAsync<MyReportListResponse>("/api/v1/reports/mine");
        Assert.True(Assert.Single(stillPending!.Items).NeedsAcknowledgement);

        using var ack = await PostCsrfAsync(studentClient, "/api/v1/reports/mine/acknowledge", new AcknowledgeReportsRequest([created.ReportId]));
        Assert.Equal(HttpStatusCode.NoContent, ack.StatusCode);
        var afterAck = await studentClient.GetFromJsonAsync<MyReportListResponse>("/api/v1/reports/mine");
        Assert.False(Assert.Single(afterAck!.Items).NeedsAcknowledgement);
    }

    private async Task GrantRoleViaCliAsync(string rawArg) =>
        await AdministrationEndpoints.GrantRoleCliAsync(factory.Services, rawArg, NullLogger.Instance);

    private static SubmittedExerciseAnswer BuildCorrectAnswer(ExerciseDraft exercise) => exercise switch
    {
        ChoiceDraft choice => new ChoiceAnswerSubmission(choice.CorrectOptionIndex),
        FillBlankDraft fill => new FillBlankAnswerSubmission(fill.CorrectOptionIndex),
        TranslationDraft tr => new GuidedTranslationAnswerSubmission(tr.AnswerTokens),
        MatchingDraft match => new MatchingAnswerSubmission(
            match.Pairs.Select(p => new MatchingPairInput(p.Left, p.Right)).ToList()),
        _ => throw new InvalidOperationException("Unsupported exercise draft")
    };

    private HttpClient Client(DatabaseApiFactory? clientFactory = null) => (clientFactory ?? factory).CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    private static async Task<RecoveryResponse> RegisterAsync(HttpClient client, string username)
    {
        using var response = await PostAuthAsync(client, "register", new RegisterAccountRequest(username, Password, true));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RecoveryResponse>())!;
    }

    private static async Task<AccountResponse> LoginAsync(HttpClient client, string username)
    {
        using var response = await PostAuthAsync(client, "login", new CredentialsRequest(username, Password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountResponse>())!;
    }

    private static async Task<HttpResponseMessage> PostAuthAsync<TBody>(HttpClient client, string route, TBody body) =>
        await PostCsrfAsync(client, $"/api/v1/auth/{route}", body);

    private static async Task<HttpResponseMessage> PostCsrfAsync<TBody>(HttpClient client, string path, TBody body)
    {
        var csrf = await client.GetFromJsonAsync<CsrfResponse>("/api/v1/auth/csrf");
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        return await client.SendAsync(request);
    }

    private sealed class FakeTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset nowUtc = initialUtc;
        public override DateTimeOffset GetUtcNow() => nowUtc;
    }
}
