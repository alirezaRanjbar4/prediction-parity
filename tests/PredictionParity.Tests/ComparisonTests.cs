using PredictionParity;

namespace PredictionParity.Tests;

public class ComparisonTests
{
    [Fact]
    public void ClassificationPairsByIdAndReportsChangesAndCoverage()
    {
        var baseline = Parse(
            """{"id":"b","prediction":"dog"}""",
            """{"id":"a","prediction":"cat"}""",
            """{"id":"c","prediction":"bird"}""");
        var candidate = Parse(
            """{"id":"d","prediction":"bird"}""",
            """{"id":"a","prediction":"cat"}""",
            """{"id":"b","prediction":"fox"}""");

        var report = ParityComparison.Compare(baseline, candidate, PredictionTask.Classification, null);

        Assert.Equal(2, report.MatchedCount);
        Assert.Equal(1, report.ChangedCount);
        Assert.Equal(0.5, report.ChangedRate);
        Assert.Equal(["c"], report.MissingIds);
        Assert.Equal(["d"], report.AddedIds);
        var difference = Assert.Single(report.Differences);
        Assert.Equal("b", difference.Id);
        Assert.Equal("dog", difference.Baseline);
        Assert.Equal("fox", difference.Candidate);
    }

    [Fact]
    public void RegressionPassesAtToleranceAndReportsOnlyLargerDeltas()
    {
        var baseline = ParseRegression(
            """{"id":"a","prediction":10}""",
            """{"id":"b","prediction":20}""");
        var candidate = ParseRegression(
            """{"id":"b","prediction":20.75}""",
            """{"id":"a","prediction":10.25}""");

        var report = ParityComparison.Compare(baseline, candidate, PredictionTask.Regression, 0.25);

        Assert.Equal(1, report.ChangedCount);
        Assert.Equal(0.75, report.MaximumAbsoluteDelta);
        var difference = Assert.Single(report.Differences);
        Assert.Equal("b", difference.Id);
        Assert.Equal(0.75, difference.AbsoluteDelta);
    }

    [Fact]
    public void EmptyCandidateReportsMissingIdsButTwoEmptySnapshotsAreInvalid()
    {
        var baseline = Parse("""{"id":"a","prediction":"cat"}""");
        var empty = Parse();
        var report = ParityComparison.Compare(baseline, empty, PredictionTask.Classification, null);

        Assert.Equal(0, report.MatchedCount);
        Assert.Null(report.ChangedRate);
        Assert.Equal(["a"], report.MissingIds);
        Assert.Throws<InvalidDataException>(() => ParityComparison.Compare(empty, empty, PredictionTask.Classification, null));
    }

    [Theory]
    [InlineData("""{"id":"a","prediction":"cat"}""" + "\n" + """{"id":"a","prediction":"dog"}""")]
    [InlineData("""{"id":"","prediction":"cat"}""")]
    [InlineData("""{"id":"a","prediction":"cat","extra":1}""")]
    [InlineData("""{"id":"a","id":"b","prediction":"cat"}""")]
    [InlineData("""{"id":"a"}""")]
    [InlineData("""{"id":"a","prediction":null}""")]
    [InlineData("""{"id":"a","prediction":42}""")]
    [InlineData("  ")]
    public void InvalidClassificationRowsAreRejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => PredictionSnapshot.Parse(json, PredictionTask.Classification, "test"));
    }

    [Theory]
    [InlineData("""{"id":"a","prediction":"1"}""")]
    [InlineData("""{"id":"a","prediction":1e309}""")]
    [InlineData("""{"id":"a","prediction":1e-400}""")]
    [InlineData("""{"id":"a","prediction":-1e-999}""")]
    [InlineData("""{"id":"a","prediction":null}""")]
    public void RegressionRequiresFiniteNumbers(string json)
    {
        Assert.Throws<InvalidDataException>(() => PredictionSnapshot.Parse(json, PredictionTask.Regression, "test"));
    }

    [Fact]
    public void DetailListsAreBoundedAndDeterministic()
    {
        var lines = Enumerable.Range(0, 101).Reverse()
            .Select(i => $$"""{"id":"id-{{i:D3}}","prediction":"a"}""");
        var baseline = PredictionSnapshot.Parse(string.Join("\n", lines), PredictionTask.Classification, "test");
        var report = ParityComparison.Compare(baseline, Parse(), PredictionTask.Classification, null);

        Assert.Equal(101, report.MissingCount);
        Assert.Equal(100, report.MissingIds.Count);
        Assert.Equal("id-000", report.MissingIds[0]);
        Assert.True(report.DetailsTruncated);
    }

    [Fact]
    public void RegressionRejectsUnrepresentableDelta()
    {
        var baseline = ParseRegression("""{"id":"a","prediction":-1e308}""");
        var candidate = ParseRegression("""{"id":"a","prediction":1e308}""");
        Assert.Throws<InvalidDataException>(() => ParityComparison.Compare(baseline, candidate, PredictionTask.Regression, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void InvalidTaskIsRejectedEvenWithoutMatchedIds(int value)
    {
        var baseline = Parse("""{"id":"a","prediction":"cat"}""");
        var candidate = Parse("""{"id":"b","prediction":"dog"}""");
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ParityComparison.Compare(baseline, candidate, (PredictionTask)value, null));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void InvalidTaskIsRejectedEvenForAnEmptySnapshot(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PredictionSnapshot.Parse("", (PredictionTask)value, "test"));
    }

    private static IReadOnlyDictionary<string, PredictionRow> Parse(params string[] lines) =>
        PredictionSnapshot.Parse(string.Join('\n', lines), PredictionTask.Classification, "test");

    private static IReadOnlyDictionary<string, PredictionRow> ParseRegression(params string[] lines) =>
        PredictionSnapshot.Parse(string.Join('\n', lines), PredictionTask.Regression, "test");
}
