# Prediction Parity

Compare two sets of model predictions offline. Prediction Parity matches rows by stable ID and reports missing, added, and changed predictions. It works with outputs from any model or training framework.

## Requirements

.NET 10 SDK to build and run from source. A .NET 10 runtime is sufficient to run the packaged tool.

## Quick start

From the repository root, run

~~~sh
dotnet run --project src/PredictionParity -- examples/classification-baseline.jsonl examples/classification-candidate.jsonl --task classification
dotnet run --project src/PredictionParity -- examples/regression-baseline.jsonl examples/regression-candidate.jsonl --task regression --tolerance 0.25
~~~

Both examples intentionally return exit code 1. The classification example has one missing ID, one added ID and one changed label. The regression example has one change above the tolerance.

## Install from a release package

Download `PredictionParity.Tool.0.1.0.nupkg` from the [latest GitHub release](https://github.com/alirezaRanjbar4/prediction-parity/releases/latest) into a local directory, then install it as a .NET tool.

~~~sh
dotnet tool install PredictionParity.Tool --global --version 0.1.0 --add-source ./downloads
prediction-parity baseline.jsonl candidate.jsonl --task classification
~~~

For regression, pass `--task regression --tolerance 0.25`. The package targets .NET 10. Run `dotnet tool uninstall PredictionParity.Tool --global` to remove it.

## Input format

Each UTF-8 JSONL file contains one object per line, with exactly the case-sensitive fields "id" and "prediction". IDs must be unique, nonblank strings of at most 128 characters without control characters. Classification predictions are nonblank strings of at most 256 characters. Regression predictions are finite JSON numbers. Nonzero values that round to zero as doubles are rejected.

~~~json
{"id":"sample-001","prediction":"cat"}
~~~

~~~json
{"id":"sample-001","prediction":12.5}
~~~

Blank lines, duplicate fields and unknown fields are rejected. A UTF-8 BOM is accepted. Each file is limited to 4 MiB, 5,000 rows and 16,384 UTF-16 code units per line. Both files cannot be empty.

## Results

The tool writes a JSON report to standard output. IDs are sorted using ordinal comparison. The report includes counts for matched, missing, added and changed rows, plus up to 100 details per category. DetailsTruncated indicates whether any list was shortened.

Classification labels are compared exactly. Regression requires a nonnegative finite absolute tolerance. A nonzero tolerance that rounds to zero as a double is rejected. A difference equal to the tolerance passes. Calculations use double precision, and a delta outside its finite range is rejected. ChangedRate is the changed count divided by matched count, and is omitted when no IDs match. MaximumAbsoluteDelta is included for matched regression rows.

Exit codes

- 0 means all IDs and predictions agree within the selected rules.
- 1 means at least one ID or prediction differs.
- 2 means invalid arguments or input. Diagnostics go to standard error.

### Sharing a summary from CI

On the main branch, add `--summary-only` to skip collecting record details.

~~~sh
dotnet run --project src/PredictionParity -- baseline.jsonl candidate.jsonl --task regression --tolerance 0.01 --summary-only
~~~

Counts, rates, maximum delta and exit codes stay the same. The three detail arrays are empty. `detailsTruncated` is true if any details were withheld. Aggregates such as the largest change may still be sensitive. This option is unavailable in the 0.1.0 package.

Reports can contain IDs and labels. Handle them according to your data policy. This tool compares predictions, and does not measure accuracy or train models.

## Build and test

~~~sh
dotnet test tests/PredictionParity.Tests -c Release
dotnet pack src/PredictionParity -c Release -o artifacts
~~~

To verify the packaged tool locally with PowerShell 7, run

~~~powershell
pwsh -File examples/Smoke.ps1
~~~

The smoke script builds the package and installs it from a local feed in an isolated directory. CI runs tests and package smoke checks on Linux and Windows.

## Scope

When calling `PredictionSnapshot.Parse` or `ParityComparison.Compare` directly, pass `PredictionTask.Classification` or `PredictionTask.Regression`. Other enum values throw `ArgumentOutOfRangeException`, including for empty or nonmatching snapshots.

Inputs must already contain stable IDs and predictions from comparable runs. The tool does not infer ID alignment, evaluate ground truth, compare probability distributions or apply relative tolerances. Use small representative snapshots when investigating changes.

For the comparison flow and implementation boundaries, see [Design](docs/design.md). For input, option and output problems, see [Troubleshooting](docs/troubleshooting.md).
