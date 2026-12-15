using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PredictionParity;

public static class Cli
{
    private const string Usage = "Usage: prediction-parity <baseline.jsonl> <candidate.jsonl> --task classification|regression [--tolerance number]";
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
            var (baselinePath, candidatePath, task, tolerance) = ParseArguments(args);
            var baseline = PredictionSnapshot.Read(baselinePath, task, "baseline");
            var candidate = PredictionSnapshot.Read(candidatePath, task, "candidate");
            var report = ParityComparison.Compare(baseline, candidate, task, tolerance);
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

    private static (string Baseline, string Candidate, PredictionTask Task, double? Tolerance) ParseArguments(string[] args)
    {
        if (args.Length < 4 || (args.Length - 2) % 2 != 0)
        {
            throw new ArgumentException(Usage);
        }

        PredictionTask? task = null;
        double? tolerance = null;
        for (var i = 2; i < args.Length; i += 2)
        {
            switch (args[i])
            {
                case "--task" when task is null:
                    task = args[i + 1] switch
                    {
                        "classification" => PredictionTask.Classification,
                        "regression" => PredictionTask.Regression,
                        _ => throw new ArgumentException("Task must be classification or regression.")
                    };
                    break;
                case "--tolerance" when tolerance is null:
                    if (!double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                        !double.IsFinite(value) || value < 0)
                    {
                        throw new ArgumentException("Tolerance must be a finite, nonnegative number.");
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

        return (args[0], args[1], task.Value, tolerance);
    }
}
