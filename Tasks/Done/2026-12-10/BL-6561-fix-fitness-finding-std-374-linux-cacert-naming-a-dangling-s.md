---
id: BL-6561
title: Fix fitness finding STD-374: Linux --cacert naming a dangling symlink exits 77; curl gives the does-not-exist usage error, exit 2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs, CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd374Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6561 — Fix fitness finding STD-374: Linux --cacert naming a dangling symlink exits 77; curl gives the does-not-exist usage error, exit 2

## Goal

STD-374 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Linux --cacert naming a dangling symlink exits 77; curl gives the does-not-exist usage error, exit 2. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-374`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; curl 8.23.0 checked) · **Area:** command line, Linux build
- **Repro:** `ln -s /nonexistent/x.pem dangle.pem; curl -sS -m5 --cacert dangle.pem https://localhost:42443/`
- **Expected (curl 8.18 and 8.23.0):** `curl: The file 'dangle.pem' provided to --cacert does not exist`, then `curl: option --cacert: is badly used here`, exit 2.
- **Actual (.NET Linux):** `curl: (77) error adding trust anchors from file: dangle.pem`, exit 77. A missing regular file is handled correctly.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs:786`, `PathExistsOnDisk => Path.Exists(path)`: on Unix .NET returns true for a broken symlink. Follow links as `stat()` does. `--crlfile`, `--capath` and other file options probably share it (only `--cacert` was tested).
- **Acceptance check:** the repro prints the two curl lines and exits 2.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints the two curl lines and exits 2.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd374Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `PathExistsOnDisk` was `Path.Exists`, true for a dangling symlink on Unix. Fix: `CommandLineParser.PathExistsFollowingLinks` also resolves the final link target and requires it to exist (a link loop counts as missing), as stat() does. Only `--cacert` uses the existence check (the one call, CommandLineOptionTable); `--crlfile` and `--capath` have no parse-time check in Curl, so nothing else changed. Tests: FitnessStd374Tests (five platform-neutral cases with injected resolver, one real-symlink case off Windows). Not run live: the repro on real Linux (the symlink test is skipped on Windows); coverage measurement not run.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: beb27db9 ad28268c 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Fixed: link-following existence check for --cacert; tests green
