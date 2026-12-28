namespace PredictionParity;

public sealed record PredictionDifference(string Id, object Baseline, object Candidate, double? AbsoluteDelta);

public sealed record ParityReport(
    string Task,
    double? AbsoluteTolerance,
    int BaselineCount,
    int CandidateCount,
    int MatchedCount,
    int MissingCount,
    int AddedCount,
    int ChangedCount,
    double? ChangedRate,
    double? MaximumAbsoluteDelta,
    IReadOnlyList<string> MissingIds,
    IReadOnlyList<string> AddedIds,
    IReadOnlyList<PredictionDifference> Differences,
    bool DetailsTruncated);

public static class ParityComparison
{
    public const int DetailLimit = 100;

    public static ParityReport Compare(
        IReadOnlyDictionary<string, PredictionRow> baseline,
        IReadOnlyDictionary<string, PredictionRow> candidate,
        PredictionTask task,
        double? absoluteTolerance) =>
        Compare(baseline, candidate, task, absoluteTolerance, DetailLimit);

    internal static ParityReport Compare(
        IReadOnlyDictionary<string, PredictionRow> baseline,
        IReadOnlyDictionary<string, PredictionRow> candidate,
        PredictionTask task,
        double? absoluteTolerance,
        int detailLimit)
    {
        if (task is not (PredictionTask.Classification or PredictionTask.Regression))
        {
            throw new ArgumentOutOfRangeException(nameof(task));
        }

        if (task == PredictionTask.Regression && (absoluteTolerance is null ||
            !double.IsFinite(absoluteTolerance.Value) || absoluteTolerance < 0))
        {
            throw new ArgumentException("Regression requires a finite, nonnegative absolute tolerance.");
        }

        if (task == PredictionTask.Classification && absoluteTolerance is not null)
        {
            throw new ArgumentException("Tolerance is only available for regression.");
        }

        if (baseline.Count == 0 && candidate.Count == 0)
        {
            throw new InvalidDataException("Both snapshots are empty.");
        }

        var missing = baseline.Keys.Except(candidate.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var added = candidate.Keys.Except(baseline.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var matched = baseline.Keys.Intersect(candidate.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var differences = new List<PredictionDifference>();
        var changed = 0;
        double? maximumDelta = null;

        foreach (var id in matched)
        {
            var before = baseline[id];
            var after = candidate[id];
            if (task == PredictionTask.Classification)
            {
                if (string.Equals(before.Label, after.Label, StringComparison.Ordinal))
                {
                    continue;
                }

                changed++;
                if (differences.Count < detailLimit)
                {
                    differences.Add(new(id, before.Label!, after.Label!, null));
                }
            }
            else
            {
                var delta = Math.Abs(after.Number!.Value - before.Number!.Value);
                if (!double.IsFinite(delta))
                {
                    throw new InvalidDataException("A regression delta exceeds the finite numeric range.");
                }

                maximumDelta = Math.Max(maximumDelta ?? 0, delta);
                if (delta <= absoluteTolerance!.Value)
                {
                    continue;
                }

                changed++;
                if (differences.Count < detailLimit)
                {
                    differences.Add(new(id, before.Number.Value, after.Number.Value, delta));
                }
            }
        }

        return new(
            task == PredictionTask.Classification ? "classification" : "regression",
            absoluteTolerance,
            baseline.Count,
            candidate.Count,
            matched.Length,
            missing.Length,
            added.Length,
            changed,
            matched.Length == 0 ? null : (double)changed / matched.Length,
            maximumDelta,
            missing.Take(detailLimit).ToArray(),
            added.Take(detailLimit).ToArray(),
            differences,
            missing.Length > detailLimit || added.Length > detailLimit || changed > detailLimit);
    }
}
