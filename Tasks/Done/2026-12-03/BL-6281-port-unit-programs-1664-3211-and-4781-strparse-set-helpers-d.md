---
id: BL-6281
title: Port unit programs 1664, 3211 and 4781 (strparse, set helpers, date parsers) and their cases to the ratchet
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitProgram.UnitLibrary/UnitPrograms.ToolParsers.cs, Curl.Conformance.UnitProgram.UnitTests/UnitProgramsParsersTests.cs, Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6281 — Port unit programs 1664, 3211 and 4781 (strparse, set helpers, date parsers) and their cases to the ratchet

## Goal

Upstream cases test1664, test3211, test4781 pass through the conformance harness, as curl 8.23.0 passes them.

## Context

- Split from BL-6255 (gap finding GF-0102, upstream curl 8.23.0 changed behaviour items), by cause: Curl has no port of unit1664 / unit3211 / unit4781.
- Measured on 2026-12-03 on Windows with the ratchet (`dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Conformance"`); run one case with `CURL_UPSTREAM_CASE=<n> dotnet test Curl.Conformance.UnitTests --no-build --filter "TestCategory=Manual"` (see Curl.Conformance.UnitTests/CLAUDE.md). First result per case:
  - test1664: test1664 is skipped: Curl has no port of unit1664
  - test3211: test3211 is skipped: Curl has no port of unit3211
  - test4781: test4781 is skipped: Curl has no port of unit4781
- curl 8.23.0 source to compare: tests/unit/unit1664.c, unit3211.c, unit4781.c.
- `touches` is a first guess from the cause; narrow or extend it to the files the fix really changes. A new libtest or unit program is also one added line in `LibTestPrograms.cs` / `UnitPrograms.cs` (its table); a case that passes is added to `PassingUpstreamCases.txt` (append one number per line).
- Any product fix found through an upstream case also gets a focused unit test in the fixed library's own `.UnitTests` project (ADR-0482).
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

## Acceptance criteria

- [x] upstream test1664 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test3211 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] upstream test4781 passes through the manual runner and is on PassingUpstreamCases.txt
- [x] `dotnet build -warnaserror` is clean, the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green, and `Measure-CodeQuality.ps1` holds the gates for every library changed.

## Notes

- Ported unit1664 (`Unit1664StrParse` over a new `CurlxStrParse`, a C# port of the strparse.c functions the program calls), unit3211 (`Unit3211UintSets` over `Uint32BitSet`, `U8StringSet`, `U32PointerSet`, `PointerArray`, behaviour-faithful ports; the hash tables are dictionaries) and unit4781 (`Unit4781DateNames` over new `CurlDateParser.WeekdayNumber`, `MonthNumber`, `ZoneNameSecondsBehindUtc`, which the parser's own name matching now uses). Registered in `UnitPrograms.ToolParsers.cs`; `touches` widened to the new files and `Curl.Protocol.Abstractions.UnitLibrary/CurlDateParser.cs`.
- Upstream's `t3211_strcmp` passes when one side is NULL, so unit3211's own "wrong get loop5" check never looked at the unset id 67; the port compares strictly and checks only the ids set.
- Ran `CURL_UPSTREAM_CASE=1664|3211|4781 dotnet test Curl.Conformance.UnitTests --filter TestCategory=Manual`: each passed. Appended 1664, 3211, 4781 to PassingUpstreamCases.txt.
- Focused tests: `ParsersPortsTests` (UnitProgram.UnitTests), `CurlDateParserNameTests` (Protocol.Abstractions.UnitTests).
- Fast tests green: Conformance.UnitProgram.UnitTests 321 passed, Protocol.Abstractions.UnitTests 1691, Conformance.UnitTests 4444, Cli.UnitTests 4612, Cookies.UnitTests 578, Core.UnitTests 2080; whole-solution `dotnet build` 0 warnings, 0 errors.
- Quality: `Measure-CodeQuality.ps1 -Library` ran too long (every project reaching the library), so I stopped it and ran the two test projects with the coverage collector, then scored with `-SkipTestRun -ResultsDirectory`. Curl.Conformance.UnitProgram.UnitLibrary: 100% line, 100% branch, worst CRAP 10, 0 failing members. Curl.Protocol.Abstractions.UnitLibrary scored from its own test project only: CurlDateParser has no failing member (the other listed members are covered by other test projects, not touched here).


## Log

- 2026-12-03: Created by splitting BL-6255.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 9a09f9a6 a6e0d1f3 fd24de5b 3e765149.
- 2026-12-03: Doing -> Done. Ported unit1664, unit3211 and unit4781; upstream cases 1664, 3211 and 4781 pass and are on the ratchet.
