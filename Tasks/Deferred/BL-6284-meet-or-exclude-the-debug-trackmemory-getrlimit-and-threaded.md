---
id: BL-6284
title: Meet or exclude the Debug, TrackMemory, getrlimit and threaded-resolver features for cases 506, 518, 537, 558, 1716, 2209 and 2210
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary/UpstreamPlatformFeatureTable.cs, Curl.Conformance.UnitLibrary/UpstreamCaseScreening.cs, Curl.Conformance.UnitTests/UpstreamCaseScreeningTests.cs]
requirement: none
created: 2026-12-03
completed:
---
# BL-6284 — Meet or exclude the Debug, TrackMemory, getrlimit and threaded-resolver features for cases 506, 518, 537, 558, 1716, 2209 and 2210

## Goal

Upstream cases test506, test518, test537, test558, test1716, test2209, test2210 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: Curl lacks (or must lack) a <features> feature the case names.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test506: test506 is skipped: the case needs Curl without the feature threaded-resolver
  - test518: test518 is skipped: Curl lacks the feature getrlimit
  - test537: test537 is skipped: Curl lacks the feature getrlimit
  - test558: test558 is skipped: Curl lacks the feature TrackMemory
  - test1716: test1716 is skipped: Curl lacks the feature Debug
  - test2209: test2209 is skipped: Curl lacks the feature Debug
  - test2210: test2210 is skipped: Curl lacks the feature Debug
- curl 8.23.0 source to compare: tests/data/test<n> <features> and tests/runtests.pl feature checks.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [ ] upstream test506 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test518 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test537 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test558 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test1716 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2209 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] upstream test2210 passes through the manual runner and is on PassingUpstreamCases.txt
- [ ] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

Decided by Claude under Stewart's delegation (no ADR: no behaviour changed). Every case names a build trait of the C build that Curl does not have, or must not pretend to have, so each is correctly skipped; no product or harness change, no case added to PassingUpstreamCases.txt, so none of the seven case criteria is ticked and the build/tests/quality criterion is not ticked either (nothing was changed to build or measure). Read from curl 8.23.0's tests/data (none of the seven is in DISABLED):

- test506 (`!threaded-resolver`, `!c-ares`): the harness declares `threaded-resolver` (UpstreamHarnessFeatures, BL-2700, ADR-0695), because Curl resolves names asynchronously on worker threads, so upstream skips this case for the same reason on a threaded-resolver curl. Curl is that build: the case is rightly skipped. Declaring the feature away to run it would be dishonest.
- test518 and test537 (`getrlimit`, precheck `lib<n> check`): runtests.pl derives the feature from a C build that can raise RLIMIT_NOFILE; the base class library has no getrlimit or setrlimit, and Lib518 and Lib537 are ported as the no-getrlimit build, whose precheck prints `system lacks necessary system function(s)` and skips the case (as the C program does). Meeting it would need libc P/Invoke that cannot be covered on Windows and holds Curl's quality gate down, for a limit (FD_SETSIZE) Curl's socket layer does not have (it never uses select). Not declared.
- test558 (`TrackMemory`, `IPv6`): checks curl's debug allocator trace `%LOGDIR/memdump` (`MEM easy.c: malloc()` and so on). Curl is managed code with no malloc tracker; emitting that file would be a fake of the C build's memdebug. Correctly skipped.
- test1716 (`Debug`, `CURL_DBG_TRUNCATE_FAIL=1`), test2209 and test2210 (`Debug`, `CURL_DBG_SOCK_WPARTIAL=50`): the environment variables are debug-build-only hooks in the C tool and in lib/ (a failing truncate of the output file; partial socket writes of 50 bytes). A release Curl, like release curl, has no such hook, and adding an env-var fault injector to the production binary changes what scripts can observe. Not added. A ported libtest or unit program meets Debug on its own (UnitProgramFeatures, LibTestOwnFeatures) only because it needs no hook; these three are command-line cases that do.

Not measured again with the manual runner: the first results in Context (measured 2026-12-03 on Windows) already name each gate, and the gates are the table above, not a failure of Curl's behaviour.
## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 31aa9dc8 e4dd4cf9 209695e7 3659a8d1 64b90ba7 d159dd25 ff4dd4c8 3e765149.
- 2026-12-03: Doing -> Deferred. every case names a C-build trait Curl correctly lacks (threaded-resolver declared, getrlimit, TrackMemory, Debug hooks); per-case reasons in Notes
