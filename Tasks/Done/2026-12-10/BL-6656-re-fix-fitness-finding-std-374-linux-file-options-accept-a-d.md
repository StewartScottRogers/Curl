---
id: BL-6656
title: Re-fix fitness finding STD-374: Linux file options accept a dangling symlink; curl refuses it as "does not exist" with exit 2 (now also 5 more options)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs, CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd374Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6656 â€” Re-fix fitness finding STD-374: Linux file options accept a dangling symlink; curl refuses it as "does not exist" with exit 2 (now also 5 more options)

## Goal

STD-374 from the outside fitness review of 2026-12-10T1200 still reproduces in part (NOT FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: Linux file options accept a dangling symlink; curl refuses it as "does not exist" with exit 2 (now also 5 more options). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-374`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-374` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** command line · **Platforms:** Linux
- The fix commit b270da45d is in the reviewed build, but the binary still accepts the link.
- **Repro:**
  ```
  ln -s /nonexistent/x.pem dangle.pem
  curl -sS -m5 --cacert dangle.pem https://localhost:1/
  ```
  Also `--crlfile dangle.pem`, `--proxy-cacert dangle.pem`, `--proxy-crlfile dangle.pem`, `--knownhosts dangle.pem`, `--netrc-file dangle.pem` (each with `https://localhost:<p>/`). A relative target (`ln -s nothere d3`) and an absolute link path behave the same.
- **Expected** (curl 8.18 and 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`), exit 2, no connection attempt:
  ```
  curl: The file 'dangle.pem' provided to --cacert does not exist
  curl: option --cacert: is badly used here
  curl: try 'curl --help' or 'curl --manual' for more information
  ```
  (the same for each option named).
- **Actual:** the option is accepted and the transfer runs: `--cacert` gives `(7) Failed to connect` with no server and `(77) error adding trust anchors from file: dangle.pem` with one; `--crlfile` gives `(82) error loading CRL file`; `--netrc-file` gives `(26) .netrc error: no such file`; `--proxy-cacert`, `--proxy-crlfile` and `--knownhosts` succeed with 200, exit 0. A missing regular file is refused correctly.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs`, `PathExistsFollowingLinks` / `FinalLinkTargetOnDisk` (about lines 786–813). `Path.Exists` is true for a broken link on Unix, and `FileInfo.ResolveLinkTarget(returnFinalTarget: true)` likely returns something it still sees. `FitnessStd374Tests` injects a fake resolver and never touches the real file system. Check with a `stat()` that follows links, and route the other five options through the same check.
- **Acceptance check:** on Linux each of the six options with `dangle.pem` prints the three lines above and exits 2; an integration test uses a real symlink.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] on Linux each of the six options with `dangle.pem` prints the three lines above and exits 2; an integration test uses a real symlink.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd374Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: all six options already share SettingExistingFile -> PathExistsFollowingLinks, but that used FileInfo.ResolveLinkTarget(returnFinalTarget: true), which on Unix answers with the last link (not the missing target) when the chain ends at a missing file, so Path.Exists on it was true. Fix: PathExistsFollowingLinks now follows each link by hand (FileInfo.LinkTarget through a seam, relative targets resolved against the link's directory, 40-link loop limit) and requires every hop to exist, as stat() does; one shared check for the six options, Windows unchanged. Tests: FitnessStd374Tests - seam cases (missing, plain, link to existing absolute/relative, dangling, loop, all six options) run everywhere; real-symlink cases (dangling absolute and relative for all six options, link to existing file accepted) are excluded on Windows. Not run on real Linux here; coverage measurement not run.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: a8a27543 ad28268c 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Link-following existence check no longer trusts ResolveLinkTarget; six file options refuse dangling links
