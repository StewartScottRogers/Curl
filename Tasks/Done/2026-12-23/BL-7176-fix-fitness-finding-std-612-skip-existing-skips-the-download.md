---
id: BL-7176
title: Fix fitness finding STD-612: `--skip-existing` skips the download when the output is a dangling link
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/PhysicalOutputPaths.cs, Hosts/Curl/Curl.Console/Internals.md, Hosts/Curl/Curl.Console.UnitTests/FitnessStd612Tests.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7176 — Fix fitness finding STD-612: `--skip-existing` skips the download when the output is a dangling link

## Goal

Finding STD-612 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-612 [Medium] (new): `--skip-existing` skips the download when the output is a dangling link

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- **Severity:** Medium (nothing saved, exit 0). **Confidence:** Confirmed. **Area:** `--skip-existing`. **Platform:** Linux; Windows equals curl.
- **Repro:** `ln -s target link; curl -sS --skip-existing -o link U/a; ls target`
- **Expected:** request sent, `target` created. `-O` and `-OJ` behave the same.
- **Actual:** no request, no file, exit 0.
- **Likely source:** `Hosts/Curl/Curl.Console/CurlCommandRunner.OutputFileName.cs` line 53, `OutputPaths.Exists`. It should follow the link.
- **Acceptance:** `target` holds the body.

## Acceptance criteria

- [x] STD-612's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Session lane 5, commit `fix(console): BL-7176 let --skip-existing download over a dangling link`.
- Cause: .NET's `File.Exists` finds a dangling link on Linux and macOS; curl's `stat` follows it. `PhysicalOutputPaths.Exists`
  now follows links off Windows. `--create-dirs` still counts a dangling link as there. Windows is unchanged.
- Expected behaviour is taken from the finding's evidence; curl was not re-measured. No ADR.
- Tests: `FitnessStd612Tests` failed (3 tests) before the fix; 3949 Curl.Console and 4712 conformance tests pass on
  Windows; 0 failing members. Its real-link test is excluded on Windows, so it has not run yet; CI runs it on Linux.
- The first criterion is unticked: it needs the built binary on Linux, which lanes may not use (bin/ deny rule, not yet
  decided by Stewart).

- 2026-12-23, lane 1 (built from 77913cc981; Windows: `dotnet run --no-build --project Hosts/Curl/Curl.Console/Curl.Console.csproj --`; Linux: the published `linux-x64` curl in WSL Ubuntu against a `socat` mock on 127.0.0.1, stopped afterwards): `ln -s target link`, then `-sS --skip-existing` with `-o link U/a`, `-O U/link` and `-OJ U/link` each sent one request, exit 0, and `target` held the body. Linux, the platform the finding names.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 67272ad9 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
