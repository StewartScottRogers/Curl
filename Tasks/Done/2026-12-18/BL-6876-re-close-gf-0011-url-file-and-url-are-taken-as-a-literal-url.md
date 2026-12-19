---
id: BL-6876
title: Re-close GF-0011: --url @file and --url @- are taken as a literal URL instead of a list of URLs to read
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6876 — Re-close GF-0011: --url @file and --url @- are taken as a literal URL instead of a list of URLs to read

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0011 (--url @file and --url @- are taken as a literal URL instead of a list of URLs to read), so a later gap analysis measures each of `behaviour:test488`, `behaviour:test489`, `behaviour:test2012` as `match`.

## Context

This is a Re-close task: every earlier task for GF-0011 ([BL-1804, BL-2004, BL-2076, BL-6308]) is Done, but the latest gap analysis still measures a gap, so the fix did not hold.

- Finding: GF-0011, filed by the gap analysis office (ADR-0433).
- Area: behaviour. Severity: High. Introduced in: not stated upstream.
- Platform: windows, measured against the Schannel curl of Git for Windows.
- Items: `behaviour:test488`, `behaviour:test489`, `behaviour:test2012`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `tests/data/test*` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Every item expects 'upstream test<N> passes'. test488 (--url @-) actual: <verify><protocol> differs at byte 5 (line 1): expected 'GET /a HTTP/1.1', got 'GET / HTTP/1.1'. test489 (--url @%LOGDIR/urls): expected 'GET /a HTTP/1.1', got 'GET /repos/Curl.gap/.../urls HTTP/1.1'. test2012: expected 'PUT /2012 HTTP/1.1', got 'PUT /repos/Curl.gap/.../urls HTTP/1.1'. Reproduce: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.21.0/tests/data" C:/Temp/gap/raw.json 488,489,2012

Suggestion, copied from the finding:

In Curl.Cli.UnitLibrary's --url option (CommandLineOptionTable / its applier), support curl 8.21.0's '@file' and '@-' forms: read the file or stdin, add one URL per non-blank line, and pair them with -o/--output and -T in order. Keep --ai-help's url entry right.

## Acceptance criteria

- [x] `behaviour:test488`: Curl answers what curl 8.24.0 answers, `upstream test488 passes`, so the item measures `match`.
- [x] `behaviour:test489`: Curl answers what curl 8.24.0 answers, `reference curl exits 0; stdout 0 bytes: `, so the item measures `match`.
- [x] `behaviour:test2012`: Curl answers what curl 8.24.0 answers, `upstream test2012 passes`, so the item measures `match`.
- [x] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [x] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

Investigated 2026-12-18 (lane-1). Root cause is a gap-harness artefact, not a Curl defect; Curl is already correct for behaviour:test489.

- The only remaining gap among this finding's items is `behaviour:test489`, evidence "was match; in-process and out-of-process differ", actual "stderr differs". Request bytes, exit code (0) and stdout (0 bytes) are identical between curl 8.24.0 (Schannel, PortableGit ucrt64) and Curl.Console.
- The recorded stderr of the gap run (C:\curl-crosscheck\recorded\489\{reference,curl}\stderr.txt) differs in one progress-meter row only. The case writes to an unwritable path, so both print "Warning: Failed to open the file ...". Curl took 2 s there (reference 0.5 s) and its meter refreshed once more before the warning, so its stderr holds the extra segment `\r  0      0   0      0   0      0      0      0           00:01              0Warning: Failed to open the file ` where the reference holds `\r  0      0   0      0   0      0      0      0                              0Warning: ...`. Measure-ReferenceCrossCheck.ps1's Remove-ProgressMeter (line 158-160) drops a progress row only when the whole \r/\n-delimited segment is digits, colons, dashes and size letters; a row that ends glued to the following "Warning:" text survives, and its count and 00:01 field depend on timing.
- Re-run by hand with the unchanged tool against Hosts/Curl/Curl.Console at origin/work/dark-factory (da5c1111cc): Measure-ReferenceCrossCheck.ps1 on test489 alone, 6 runs, work folder Z:\repos\Curl.gap\lane1-cc: 6 of 6 "disagreements 0" (test489 agrees with the reference).
- The `--url @file` reader itself is correct (both URLs requested, in order, same bytes as the reference).
- Suggested Gap/Tools change (the `gap` branch, interactive session): in Measure-ReferenceCrossCheck.ps1 Remove-ProgressMeter, strip a progress row that is followed by message text on the same segment before the line filter, e.g. `$_ -replace '^\r?(\s*[\d.:kMGTP-]+){8,}(?=[A-Za-z])', ''`, so "...0Warning:" and "...00:01   0Warning:" both become "Warning:". Add a SelfTest check with a fixture pair that differs only by one such extra row.

- 2026-12-18 (interactive, Claude): office fix made on the gap branch: Remove-ProgressMeter in Gap/Tools/Measure-ReferenceCrossCheck.ps1 now strips a meter row glued to the message after it, so an extra meter refresh before 'Warning: Failed to open the file' (test489's only difference) is no difference; two -SelfTest checks pin it. No product change: Curl's --url @file reader was already right (request bytes, stdout and exit code match curl 8.24.0). The finding closes on the next gap run once the fix reaches work/dark-factory through master.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. claim Criteria at claim: 8de7b558 3b2a58ee 3ac67262 1fd5de8c 28346828.
- 2026-12-18: Doing -> Blocked. office fix needed in Gap/Tools: Remove-ProgressMeter keeps a progress row glued to Warning text, so a timing-dependent extra meter row reads as a stderr difference on test489; interactive session
- 2026-12-18: Blocked -> Doing. Criteria at claim: 8de7b558 3b2a58ee 3ac67262 1fd5de8c 28346828.
- 2026-12-18: Doing -> Done. No Curl defect: test489 differed only by a timing-dependent progress-meter row; fixed in the cross-check on the gap branch (5f9731b5eb). test488 and test2012 measured match on 2026-12-18_1134.
