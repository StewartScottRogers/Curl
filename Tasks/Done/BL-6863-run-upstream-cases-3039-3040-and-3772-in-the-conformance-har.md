---
id: BL-6863
title: Run upstream cases 3039, 3040 and 3772 in the conformance harness: the progress-line strip rule and the test3772.pl command
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamPerlMatchExtraction.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/UpstreamTest3772Script.cs, Conformance/Harness/Curl.Conformance.UnitLibrary/IUpstreamPerlLineEdit.cs, Conformance/Harness/Curl.Conformance.UnitTests/UpstreamPerlCommandScripts.Test3772.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt, Transfer/Engine/Curl.Engine.UnitLibrary/ParallelTransferProgress.cs]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6863 — Run upstream cases 3039, 3040 and 3772 in the conformance harness: the progress-line strip rule and the test3772.pl command

## Goal

Upstream cases 3039 and 3040 (a strip rule that extracts a progress-meter line) and 3772 (a command of type perl) run in the conformance harness and pass, so the gap office can measure them.

## Context

Curl 8.24.0 cases. The harness carries out Perl strip lines as IUpstreamPerlLineEdit (no Perl is run) and Perl commands as registered C# interpretations (UpstreamPerlCommandScripts.*).

## Acceptance criteria

- [x] The strip line `$_ = /PATTERN/ ? "$1 $2 $3 $4\r\n" : "";` is carried out by its own IUpstreamPerlLineEdit with unit tests.
- [x] test3772.pl has a C# interpretation with unit tests, registered one per file.
- [x] Cases 3039, 3040 and 3772 are on PassingUpstreamCases.txt and pass (3772 is held off Windows by its !win32 feature).
- [x] Curl.Conformance.UnitLibrary and Curl.Engine.UnitLibrary have no member outside the four gates.

## Notes

Harness: `UpstreamPerlMatchExtraction` (own file, one more form in `IUpstreamPerlLineEdit.Parse`) carries out the strip line of 3039 and 3040; `UpstreamTest3772Script` (registered in `UpstreamPerlCommandScripts.Test3772.cs`) runs curl in process with a held-open stdin and a five second alarm. Nothing shells out to Perl. 3772 is `!win32` upstream, so the ratchet holds it off Windows (ADR-0488); the in-process probe on Windows gave exit 28.

Product fix: case 3040 then measured a Curl difference. After retries that keep bytes, the 206 attempt reports only its remaining Content-Length (15), so the meter's total stayed 15 and the last line read `173 -- 26 0`. Curl 8.24.0's `xferinfo_cb` (tool_progress.c) adds `dlretry` to `dltotal` whenever `dltotal` is known; `ParallelTransferProgress.ReportDownloaded` now does the same, with a focused test in `ParallelProgressMeterTests`.

Gap tool: `Gap/Tools/Measure-UpstreamCases.cs` needs the new script registered, in `PerlCommandScriptsFor` (its dictionary, after the `UpstreamTest1707Script` line, line 325): `[UpstreamTest3772Script.ScriptName] = new UpstreamTest3772Script(TimeProvider.System).RunAsync,` (an instance method, as `UpstreamManagenScript`). The strip rule needs nothing there: `IUpstreamPerlLineEdit.Parse` is shared. Gap/ is read-only for a lane.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 12759e49 e9863b2e 1455a3f8 84999969.
- 2026-12-17: Doing -> Done. Cases 3039, 3040 and 3772 run in the harness and pass (3772 held off Windows)
