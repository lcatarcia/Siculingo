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
        var publishedLesson = Assert.Single(publishedUnits[1].Lessons);
        Assert.Equal(first.Id, publishedLesson.Id);
        Assert.Equal("locked", publishedLesson.Status);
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

        using var editorReportsDenied = await editorClient.GetAsync("/api/v1/admin/reports");
        Assert.Equal(HttpStatusCode.Forbidden, editorReportsDenied.StatusCode);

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

    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions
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
