using System.Text;
using System.Text.Json;

namespace PredictionParity;

public enum PredictionTask
{
    Classification,
    Regression
}

public sealed record PredictionRow(string Id, string? Label, double? Number);

public static class PredictionSnapshot
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public const int MaxRows = 5000;
    private const int MaxLineLength = 16384;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static IReadOnlyDictionary<string, PredictionRow> Read(string path, PredictionTask task, string name)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxBytes)
        {
            throw new InvalidDataException($"{name}: input exceeds {MaxBytes} bytes.");
        }

        using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = stream.Read(buffer)) > 0)
        {
            if (bytes.Length + read > MaxBytes)
            {
                throw new InvalidDataException($"{name}: input exceeds {MaxBytes} bytes.");
            }

            bytes.Write(buffer, 0, read);
        }

        var text = StrictUtf8.GetString(bytes.GetBuffer(), 0, checked((int)bytes.Length));
        if (text.StartsWith('\uFEFF'))
        {
            text = text[1..];
        }

        return Parse(text, task, name);
    }

    public static IReadOnlyDictionary<string, PredictionRow> Parse(string text, PredictionTask task, string name)
    {
        if (task is not (PredictionTask.Classification or PredictionTask.Regression))
        {
            throw new ArgumentOutOfRangeException(nameof(task));
        }

        var rows = new Dictionary<string, PredictionRow>(StringComparer.Ordinal);
        using var reader = new StringReader(text);
        string? line;
        var lineNumber = 0;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (lineNumber > MaxRows || line.Length > MaxLineLength || string.IsNullOrWhiteSpace(line))
            {
                throw Invalid(name, lineNumber, "blank line or input limit exceeded");
            }

            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    throw Invalid(name, lineNumber, "expected an object");
                }

                JsonElement id = default;
                JsonElement prediction = default;
                foreach (var property in root.EnumerateObject())
                {
                    switch (property.Name)
                    {
                        case "id" when id.ValueKind == JsonValueKind.Undefined:
                            id = property.Value;
                            break;
                        case "prediction" when prediction.ValueKind == JsonValueKind.Undefined:
                            prediction = property.Value;
                            break;
                        default:
                            throw Invalid(name, lineNumber, "unknown or duplicate property");
                    }
                }

                if (id.ValueKind != JsonValueKind.String)
                {
                    throw Invalid(name, lineNumber, "id must be a string");
                }

                var key = id.GetString();
                if (string.IsNullOrWhiteSpace(key) || key.Length > 128 || key.Any(char.IsControl))
                {
                    throw Invalid(name, lineNumber, "id must be nonblank, at most 128 characters, and contain no control characters");
                }

                string? label = null;
                double? number = null;
                if (task == PredictionTask.Classification)
                {
                    if (prediction.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(label = prediction.GetString()) || label.Length > 256)
                    {
                        throw Invalid(name, lineNumber, "classification prediction must be a nonblank string of at most 256 characters");
                    }
                }
                else
                {
                    if (prediction.ValueKind != JsonValueKind.Number ||
                        !prediction.TryGetDouble(out var value) || !double.IsFinite(value))
                    {
                        throw Invalid(name, lineNumber, "regression prediction must be a finite number");
                    }

                    if (value == 0 && NumericText.HasNonzeroSignificand(prediction.GetRawText()))
                    {
                        throw Invalid(name, lineNumber, "regression prediction is too small to represent as a nonzero double");
                    }

                    number = value;
                }
                if (!rows.TryAdd(key, new PredictionRow(key, label, number)))
                {
                    throw Invalid(name, lineNumber, "duplicate id");
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                throw Invalid(name, lineNumber, "invalid JSON");
            }
        }

        return rows;
    }

    private static InvalidDataException Invalid(string name, int line, string message) =>
        new($"{name}, line {line}: {message}.");
}
