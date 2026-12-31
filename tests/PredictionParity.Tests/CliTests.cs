using PredictionParity;

namespace PredictionParity.Tests;

public class CliTests
{
    [Fact]
    public void SummaryOnlyHidesIdentifiersAndPredictionsWhileKeepingExitAndCounts()
    {
        using var files = new TemporaryFiles();
        var before = files.Write("a.jsonl", """
            {"id":"private-id","prediction":"private-before"}
            {"id":"private-removed","prediction":"x"}
            """);
        var after = files.Write("b.jsonl", """
            {"id":"private-id","prediction":"private-after"}
            {"id":"private-added","prediction":"y"}
            """);

        var result = Run(before, after, "--summary-only", "--task", "classification");
        Assert.Equal(1, result.Code);
        Assert.Empty(result.Error);
        Assert.DoesNotContain("private-", result.Output);
        using var json = System.Text.Json.JsonDocument.Parse(result.Output);
        var report = json.RootElement;
        foreach (var key in new[] { "changedCount", "addedCount", "missingCount" })
            Assert.Equal(1, report.GetProperty(key).GetInt32());
        foreach (var key in new[] { "differences", "addedIds", "missingIds" })
            Assert.Equal(0, report.GetProperty(key).GetArrayLength());
        Assert.True(report.GetProperty("detailsTruncated").GetBoolean());
        Assert.Equal(0, Run(before, before, "--task", "classification", "--summary-only").Code);
        Assert.Equal(2, Run(before, after, "--summary-only", "--task", "classification", "--summary-only").Code);
        Assert.Contains("private-before", Run(before, after, "--task", "classification").Output);
    }

    [Fact]
    public void InvalidSurrogateReportsLineWithoutEchoingTheRow()
    {
        using var files = new TemporaryFiles();
        var path = files.Write("bad.jsonl", """{"id":"private-id","prediction":"\uD800"}""");
        var result = Run(path, path, "--task", "classification");
        Assert.Equal(2, result.Code);
        Assert.Empty(result.Output);
        Assert.Contains("baseline, line 1", result.Error);
        Assert.DoesNotContain("private-id", result.Error);
    }

    [Fact]
    public void ExitCodesSeparateParityDifferencesAndInvalidInput()
    {
        using var files = new TemporaryFiles();
        var baseline = files.Write("baseline.jsonl", """{"id":"a","prediction":"cat"}""");
        var candidate = files.Write("candidate.jsonl", """{"id":"a","prediction":"dog"}""");

        var equal = Run(baseline, baseline, "--task", "classification");
        var changed = Run(baseline, candidate, "--task", "classification");
        var invalid = Run(baseline, candidate, "--task", "regression", "--tolerance", "NaN");

        Assert.Equal(0, equal.Code);
        Assert.Contains("\"changedCount\": 0", equal.Output);
        Assert.Equal(1, changed.Code);
        Assert.Contains("\"changedCount\": 1", changed.Output);
        Assert.Equal(2, invalid.Code);
        Assert.Empty(invalid.Output);
        Assert.NotEmpty(invalid.Error);
    }

    [Theory]
    [InlineData("1e-400")]
    [InlineData("-1e-999")]
    public void ToleranceThatRoundsToZeroIsRejected(string tolerance)
    {
        using var files = new TemporaryFiles();
        var path = files.Write("valid.jsonl", """{"id":"a","prediction":0}""");
        var result = Run(path, path, "--task", "regression", "--tolerance", tolerance);

        Assert.Equal(2, result.Code);
        Assert.Empty(result.Output);
        Assert.NotEmpty(result.Error);
    }

    [Fact]
    public void LiteralZeroAndRepresentableSubnormalRemainValid()
    {
        using var files = new TemporaryFiles();
        var baseline = files.Write("baseline.jsonl", """{"id":"a","prediction":0e-999}""");
        var candidate = files.Write("candidate.jsonl", """{"id":"a","prediction":5e-324}""");
        Assert.Equal(1, Run(baseline, candidate, "--task", "regression", "--tolerance", "-0e-999").Code);
    }

    [Fact]
    public void InvalidUtf8ProducesNoReport()
    {
        using var files = new TemporaryFiles();
        var invalid = files.WriteBytes("invalid.jsonl", [0xff]);
        var valid = files.Write("valid.jsonl", """{"id":"a","prediction":"cat"}""");

        var result = Run(invalid, valid, "--task", "classification");

        Assert.Equal(2, result.Code);
        Assert.Empty(result.Output);
        Assert.NotEmpty(result.Error);
    }

    [Theory]
    [InlineData("--task", "regression")]
    [InlineData("--task", "classification", "--tolerance", "0")]
    [InlineData("--task", "classification", "--task", "classification")]
    [InlineData("--task", "regression", "--tolerance", "-1")]
    public void InvalidOptionsReturnTwo(params string[] options)
    {
        var result = Run(["baseline", "candidate", .. options]);
        Assert.Equal(2, result.Code);
        Assert.Empty(result.Output);
    }

    private static (int Code, string Output, string Error) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Cli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private sealed class TemporaryFiles : IDisposable
    {
        private readonly string directory = Directory.CreateTempSubdirectory("prediction-parity-tests-").FullName;

        public string Write(string name, string content)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllText(path, content);
            return path;
        }

        public string WriteBytes(string name, byte[] content)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllBytes(path, content);
            return path;
        }

        public void Dispose() => Directory.Delete(directory, recursive: true);
    }
}
