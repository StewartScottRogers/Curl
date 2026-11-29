# ADR-1513: Conformance harness regex matches run for one minute before they are abandoned

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6164
- Decided by Claude under Stewart's delegation

## Context

`UpstreamRegex.MatchTimeout` bounds each regular expression match of the conformance harness: a
case's strip patterns and the C# interpretations of upstream's scripts. BL-1718 set it to
10 seconds. .NET measures it in wall-clock time, so time the matching thread waits for a
processor counts against it.

In CI run 46298806809 on `windows-latest`, `Scan_LongLineMatchingNoPattern_FinishesInsideTheMatchTimeout`
and `Check_TheVendoredFiles_WritesOk` each failed after 27 seconds with
`RegexMatchTimeoutException`. On the development machine the slowest pattern timed from the first,
over its 200,000-character line, takes about 25 ms; the second matches the lines of Markdown files. The whole
`Curl.Conformance.UnitTests` run took 4 minutes there, against 1 minute 9 seconds in the same
run's quality job.

## Decision

The limit is one minute.

## Why

- The patterns are the harness's own or the vendored cases', not untrusted input. The limit only
  has to stop a pattern that backtracks without end, and a minute still does.
- A longer limit costs a passing run nothing.
- Removing the limit would let a runaway pattern hang the test run.
- A limit per script would leave every other interpretation open to the same failure.

## Consequences

A pattern that backtracks without end is reported after a minute instead of after 10 seconds. A
case run by the harness is still bounded by the case's own time limit.
