using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Siculingo.Infrastructure.Editorial;
using Siculingo.Infrastructure.Persistence;

namespace Siculingo.Api.Features.Learning;

internal static class PronunciationReferenceEndpoints
{
    internal static readonly IReadOnlyDictionary<(string Id, string Phrase), string> References =
        new Dictionary<(string Id, string Phrase), string>
    {
        [("saluti-voce-01", "Talè!")] = "CAT-01",
        [("saluti-voce-02", "Amunìnni!")] = "CAT-02",
        [("saluti-voce-03", "A prestu!")] = "CAT-03",
        [("saluti-voce-04", "Amunìnni peri peri!")] = "CAT-04",
        [("nomi-voce-01", "Sugnu Luca")] = "CAT-05",
        [("nomi-voce-02", "Sugnu di Catania")] = "CAT-06",
        [("nomi-voce-03", "Comu ti chiami?")] = "CAT-07",
        [("nomi-voce-04", "Talè u carusu")] = "CAT-08",
        [("stare-voce-01", "Staju beni")] = "CAT-09",
        [("stare-voce-02", "Chi camurrìa!")] = "CAT-10",
        [("stare-voce-03", "Avaia!")] = "CAT-11",
        [("stare-voce-04", "Accussì accussì. E tu?")] = "CAT-12"
    };

    internal static void MapPronunciationReferences(this RouteGroupBuilder group)
    {
        group.MapGet("/attempts/{attemptId:guid}/exercises/{exerciseId}/reference-audio", GetReferenceAudio)
            .WithName("GetPronunciationReferenceAudio")
            .Produces(StatusCodes.Status200OK, contentType: "audio/mpeg")
            .Produces(StatusCodes.Status206PartialContent, contentType: "audio/mpeg")
            .ProducesProblem(401).ProducesProblem(404);
        group.MapGet("/attempts/{attemptId:guid}/exercises/{exerciseId}/audio", GetExerciseAudio)
            .WithName("GetExerciseAudio")
            .Produces(StatusCodes.Status200OK, contentType: "audio/mpeg")
            .Produces(StatusCodes.Status206PartialContent, contentType: "audio/mpeg")
            .ProducesProblem(401).ProducesProblem(404);
    }

    private static async Task<IResult> GetExerciseAudio(Guid attemptId, string exerciseId, ClaimsPrincipal principal,
        SiculingoDbContext db, IConfiguration configuration, IWebHostEnvironment environment, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return TypedResults.Unauthorized();

        var directory = ResolveDirectory(configuration, environment);
        if (directory is null)
            return Unavailable();

        var snapshotJson = await db.LessonAttempts.AsNoTracking()
            .Where(attempt => attempt.Id == attemptId && attempt.UserId == userId)
            .Select(attempt => attempt.LessonSnapshotJson)
            .SingleOrDefaultAsync(cancellationToken);
        if (snapshotJson is null)
            return Unavailable();

        var audioId = PilotDraft.ParseLesson(snapshotJson).Exercises
            .Where(item => item.Id == exerciseId)
            .Select(item => item switch
            {
                DictationDraft dictation => dictation.AudioId,
                AudioContextDraft context => context.AudioId,
                _ => null
            })
            .FirstOrDefault();
        if (!AudioClip.ValidId(audioId))
            return Unavailable();

        var path = Path.Combine(directory, $"{audioId}.mp3");
        return File.Exists(path) ? TypedResults.PhysicalFile(path, "audio/mpeg", enableRangeProcessing: true) : Unavailable();
    }

    private static string? ResolveDirectory(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var directory = configuration["Pronunciation:ReferenceDirectory"];
        if (string.IsNullOrWhiteSpace(directory))
            return null;
        if (!Path.IsPathFullyQualified(directory)
            || (environment.WebRootPath is { Length: > 0 } webRoot
                && IsWithinDirectory(webRoot, directory)))
            throw new InvalidOperationException("The pronunciation reference directory must be absolute and outside the public web root.");
        return directory;
    }

    private static async Task<IResult> GetReferenceAudio(Guid attemptId, string exerciseId, ClaimsPrincipal principal,
        SiculingoDbContext db, IConfiguration configuration, IWebHostEnvironment environment, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return TypedResults.Unauthorized();

        var directory = ResolveDirectory(configuration, environment);
        if (directory is null)
            return Unavailable();
        var snapshotJson = await db.LessonAttempts.AsNoTracking()
            .Where(attempt => attempt.Id == attemptId && attempt.UserId == userId &&
                attempt.Answers.Any(answer => answer.ExerciseId == exerciseId && answer.IsCorrect == false))
            .Select(attempt => attempt.LessonSnapshotJson)
            .SingleOrDefaultAsync(cancellationToken);
        if (snapshotJson is null)
            return Unavailable();

        var exercise = PilotDraft.ParseLesson(snapshotJson).Exercises
            .OfType<PronunciationDraft>().SingleOrDefault(item => item.Id == exerciseId);
        if (exercise is null || !References.TryGetValue((exercise.Id, exercise.Phrase), out var reference))
            return Unavailable();

        var path = Path.Combine(directory, $"{reference}.mp3");
        return File.Exists(path) ? TypedResults.PhysicalFile(path, "audio/mpeg", enableRangeProcessing: true) : Unavailable();
    }

    private static bool IsWithinDirectory(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return !Path.IsPathRooted(relative) && relative != ".."
            && !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private static ProblemHttpResult Unavailable() =>
        TypedResults.Problem(statusCode: 404, title: "Audio di riferimento non disponibile");
}
