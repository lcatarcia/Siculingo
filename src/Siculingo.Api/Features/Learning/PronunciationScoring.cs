using System.Text.Json;
using Siculingo.Infrastructure.Editorial;

namespace Siculingo.Api.Features.Learning;

internal sealed class PronunciationScoring
{
    private readonly Dictionary<string, double[][]>? references;

    public PronunciationScoring(IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("Pronunciation:ExperimentalScoringEnabled"))
            return;

        var path = configuration["Pronunciation:FeatureFile"];
        if (string.IsNullOrEmpty(path) || !Path.IsPathFullyQualified(path))
            throw new InvalidOperationException("Experimental pronunciation requires an absolute feature file path.");
        references = JsonSerializer.Deserialize<Dictionary<string, double[][]>>(File.ReadAllText(path));
        if (references is null || references.Count != PronunciationReferenceEndpoints.References.Count
            || PronunciationReferenceEndpoints.References.Values.Any(id =>
                !references.TryGetValue(id, out var frames) || !Valid(frames)))
            throw new InvalidOperationException("Experimental pronunciation requires 12 valid reference feature sequences.");
    }

    internal bool IsEnabled(PronunciationDraft exercise) =>
        references is not null && PronunciationReferenceEndpoints.References.ContainsKey((exercise.Id, exercise.Phrase));

    internal static bool Valid(double[][]? frames) =>
        frames is { Length: >= 6 and <= 505 }
        && frames.All(frame => frame is { Length: 12 } && frame.All(value => double.IsFinite(value) && Math.Abs(value) <= 25));

    internal bool? Evaluate(PronunciationDraft exercise, double[][] sample)
    {
        var expected = PronunciationReferenceEndpoints.References[(exercise.Id, exercise.Phrase)];
        var ranked = references!.Select(item => (Id: item.Key, Cost: Distance(sample, item.Value)))
            .OrderBy(item => item.Cost).Take(2).ToArray();
        var best = ranked[0];
        // These conservative thresholds are for the experimental closed phrase set, not a phonetic grade.
        if (!double.IsFinite(best.Cost) || ranked[1].Cost - best.Cost < .18)
            return null;
        if (best.Id == expected)
            return best.Cost <= .85 ? true : null;
        return best.Cost <= .65 ? false : null;
    }

    private static double Distance(double[][] first, double[][] second)
    {
        if (first.Length > second.Length) return Distance(second, first);
        if (second.Length > first.Length * 1.8) return double.PositiveInfinity;
        var band = Math.Max(6, (int)Math.Ceiling(second.Length * .22));
        var previous = new double[second.Length + 1];
        var current = new double[second.Length + 1];
        Array.Fill(previous, double.PositiveInfinity);
        previous[0] = 0;
        for (var i = 1; i <= first.Length; i++)
        {
            Array.Fill(current, double.PositiveInfinity);
            var center = i * (double)second.Length / first.Length;
            for (var j = Math.Max(1, (int)Math.Floor(center - band)); j <= Math.Min(second.Length, Math.Ceiling(center + band)); j++)
            {
                var sum = 0.0;
                for (var k = 0; k < 12; k++)
                {
                    var delta = first[i - 1][k] - second[j - 1][k];
                    sum += delta * delta;
                }
                var cost = Math.Sqrt(sum);
                current[j] = Math.Min(Math.Min(previous[j], current[j - 1]) + cost, previous[j - 1] + 2 * cost);
            }
            (previous, current) = (current, previous);
        }
        return previous[second.Length] / (first.Length + second.Length);
    }
}
