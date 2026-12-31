# Design

Prediction Parity compares two already-produced prediction snapshots. It does not load or execute a model.

## Flow

1. The command line validates the task, file paths and regression tolerance.
2. The snapshot reader streams each file, checks its byte limit, decodes strict UTF-8 and parses one JSON object per line.
3. Each row is stored by its unique, case-sensitive ID. Duplicate IDs and malformed rows stop the comparison.
4. The comparer sorts IDs using ordinal comparison, separates missing, added and matched rows, and evaluates matched predictions.
5. The CLI writes one JSON report. Exit code 0 means no differences, 1 means data differences, and 2 means invalid arguments or input.

## Comparison rules

Classification compares label strings with ordinal, case-sensitive equality. Regression parses finite IEEE 754 double values and compares each matched pair with absolute tolerance. A delta equal to the tolerance passes. A non-finite delta is rejected. Nonzero input values and CLI tolerances that round to zero as doubles are rejected before comparison.

Missing IDs, added IDs and changed prediction details are listed in sorted order, up to 100 entries per list. The corresponding counts include every row, even when details are truncated. The report contains source IDs and, for classification, labels. Keep inputs and reports within the data policy for those values.

## Boundaries

The inputs must already be aligned with stable IDs. The tool does not calculate accuracy, read ground truth, train or invoke models, compare probability distributions, infer statistical significance, use relative tolerance or contact a service. See the [README](../README.md) for input limits and exact file format.
