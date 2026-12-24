# ADR-1911: A later group's request method conflict leaves the earlier transfers unperformed under `-Z`

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7321
- Decided by Claude under Stewart's delegation.
- Completes ADR-1901, which left this case out.

## Context

Measured on curl 8.24.0 (Windows) with `-Z URL --next -I -d c URL2`: no request is made. The warning
`You can only select one HTTP request method!` is written, then `curl: (2) Failed initialization` and the `-w` output
once per transfer of the earlier groups, and the exit code is 2. `-s` in any group drops the warning and the failure
lines, `-sS` drops only the warning. A group after the conflicting one that has no URL is never reached. A `-w` line feed is written as LF on Windows when
any of the failed transfers would have sent its body (or `-D -` headers) to standard output, and as CR LF when all of
them name an `-o` file; the same holds for ADR-1901's refused group, which wrote CR LF until this task. With
`--parallel-max 1` and two earlier URLs, the first is performed and the second ends with exit 42.

## Decision

`CurlCommandRunner.RefuseLaterMethodConflictAsync` follows the above, under the same conditions as ADR-1901's refused
group: a run with more transfers than `--parallel-max`, with a `-T` file or with an output option left over runs the
earlier groups as before, then reports the conflict.

## Consequences

`NextGroupMethodConflictTests` pins it. The `--parallel-max` overflow is not modelled: Curl performs both earlier
transfers and exits 2, where curl aborts the second.
