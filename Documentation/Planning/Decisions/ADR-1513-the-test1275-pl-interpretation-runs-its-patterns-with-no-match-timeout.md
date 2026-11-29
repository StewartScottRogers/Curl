# ADR-1513: The `test1275.pl` interpretation runs its patterns with no match timeout

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6165
- Decided by Claude under Stewart's delegation

## Context

`UpstreamTest1275Script` interprets upstream's `tests/test1275.pl`, running three fixed patterns over
every line of the vendored Markdown files. Each ran with `UpstreamRegex.MatchTimeout`, 10 seconds
(BL-1718).

On 2026-11-29 `Check_TheVendoredFiles_WritesOk` failed on Windows in CI run 46298806809: a
`RegexMatchTimeoutException` from the match in `FindWordInsideLine`, the test having run 27 seconds.
.NET measures a match timeout in elapsed time, so a stall of the machine counts against the match
that was running.

## Decision

The three patterns run with `Regex.InfiniteMatchTimeout`.

## Why

- The patterns are written in this code, not read from a test case, and each takes time linear in the
  line: two are anchored at the start with one backtracking pass, and the third tries a fixed-length
  alternation at each position. None can backtrack without end, which is what the timeout guards
  against.
- A longer timeout only moves the length of stall that fails the check.
- The conformance run still bounds case 1275: the case runner has its own time limit and runs a
  failing listed case once more.

## Consequences

- `UpstreamRegex.MatchTimeout` stays for the other patterns, including those test cases supply.
- `Check_AVeryLongLineOfPeriodsAndSpaces_IsReadToItsLowercaseWord` reads a line of 600,000
  characters; a change that made a pattern take more than linear time would stall it.
