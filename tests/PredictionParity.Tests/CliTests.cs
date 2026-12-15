using PredictionParity;

namespace PredictionParity.Tests;

public class CliTests
{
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
