# Changelog

## Unreleased

Reject nonzero regression predictions and CLI tolerances that round to zero when parsed as doubles.

Add `--summary-only` for CI reports without identifiers or individual predictions. Malformed Unicode escapes now produce a line-numbered input error and exit 2.

Reject invalid `PredictionTask` values in the parsing and comparison APIs even when snapshots are empty or have no matching IDs.

## 0.1.0 - 2026-12-17

- Add offline classification and regression snapshot comparison.
- Add deterministic JSON reports, bounded input validation and CLI exit codes.
- Include sample snapshots, tests and package smoke checks.
