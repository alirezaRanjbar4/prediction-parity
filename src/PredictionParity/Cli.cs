using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PredictionParity;

public static class Cli
{
    private const string Usage = "Usage: prediction-parity <baseline.jsonl> <candidate.jsonl> --task classification|regression [--tolerance number] [--summary-only]\n--summary-only  Keep counts and metrics without IDs or prediction details.";
    private static readonly JsonSerializerOptions ReportOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 1 && args[0] is "--help" or "-h")
        {
            output.WriteLine(Usage);
            return 0;
        }

        try
        {
            var (baselinePath, candidatePath, task, tolerance, summaryOnly) = ParseArguments(args);
            var baseline = PredictionSnapshot.Read(baselinePath, task, "baseline");
            var candidate = PredictionSnapshot.Read(candidatePath, task, "candidate");
            var report = ParityComparison.Compare(baseline, candidate, task, tolerance, summaryOnly ? 0 : ParityComparison.DetailLimit);
            output.WriteLine(JsonSerializer.Serialize(report, ReportOptions));
            return report.MissingCount + report.AddedCount + report.ChangedCount == 0 ? 0 : 1;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
        {
            error.WriteLine(ex.Message);
            return 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            error.WriteLine("Unable to read an input file as UTF-8.");
            return 2;
        }
    }

    private static (string Baseline, string Candidate, PredictionTask Task, double? Tolerance, bool SummaryOnly) ParseArguments(string[] args)
    {
        if (args.Length < 4)
        {
            throw new ArgumentException(Usage);
        }

        PredictionTask? task = null;
        double? tolerance = null;
        var summaryOnly = false;
        for (var i = 2; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--summary-only" when !summaryOnly:
                    summaryOnly = true;
                    break;
                case "--task" when task is null && i + 1 < args.Length:
                    task = args[++i] switch
                    {
                        "classification" => PredictionTask.Classification,
                        "regression" => PredictionTask.Regression,
                        _ => throw new ArgumentException("Task must be classification or regression.")
                    };
                    break;
                case "--tolerance" when tolerance is null && i + 1 < args.Length:
                    var toleranceText = args[++i];
                    if (!double.TryParse(toleranceText, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                        !double.IsFinite(value) || value < 0 ||
                        (value == 0 && NumericText.HasNonzeroSignificand(toleranceText)))
                    {
                        throw new ArgumentException("Tolerance must be a finite, nonnegative number representable as a double.");
                    }

                    tolerance = value;
                    break;
                default:
                    throw new ArgumentException(Usage);
            }
        }

        if (task is null || (task == PredictionTask.Regression && tolerance is null) ||
            (task == PredictionTask.Classification && tolerance is not null))
        {
            throw new ArgumentException(Usage);
        }

        return (args[0], args[1], task.Value, tolerance, summaryOnly);
    }
}
