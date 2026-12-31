# Troubleshooting

## Exit code 1

The files were valid, and at least one ID or prediction differed. Read the JSON counts for missing, added and changed rows. A regression delta greater than the supplied absolute tolerance counts as a change.

## Exit code 2

The command line or an input file is invalid. The diagnostic is written to standard error. Check that:

- The task is exactly `classification` or `regression`.
- Regression includes a finite, nonnegative `--tolerance` that does not round from a nonzero value to zero. Classification does not accept a tolerance.
- Both paths identify readable UTF-8 JSONL files.
- Each nonblank line contains exactly the string fields `id` and `prediction` for classification, or a finite JSON number for regression. Nonzero numbers that round to zero as doubles are rejected.
- IDs are unique, nonblank and at most 128 characters. Labels are nonblank and at most 256 characters.
- Each file stays within 4 MiB, 5,000 rows and 16,384 UTF-16 code units per line.
- At least one snapshot contains a row.

Unknown or duplicate JSON fields and blank lines are rejected. A UTF-8 BOM at the start of a file is accepted.

## Details are shortened

The report keeps full counts but includes no more than 100 IDs or changed prediction details per category. `detailsTruncated` indicates that a detail list is incomplete. Reduce the input to a representative subset when investigating individual records.

## Protect report contents

Reports include IDs and may include prediction labels. Use synthetic IDs and labels when sharing reports publicly. The tool reads local files and does not send their contents to a remote service.
