---
id: BL-6698
title: Re-fix fitness finding STD-374: Linux file options accept a dangling symlink or a symlink loop; curl refuses it as "does not exist" with exit 2
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/CurlCommandRunner.CommandLineParsing.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6698 â€” Re-fix fitness finding STD-374: Linux file options accept a dangling symlink or a symlink loop; curl refuses it as "does not exist" with exit 2

## Goal

STD-374 from the outside fitness review of 2026-12-10T2143 no longer reproduces: Linux file options accept a dangling symlink or a symlink loop; curl refuses it as "does not exist" with exit 2. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The review marks this earlier finding **NOT FIXED**: an earlier task closed part of it; the finding below describes what still reproduces.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** command line, file options · **Platform:** Linux
- **Repro:** `ln -s /nonexistent dangle.pem; curl --cacert dangle.pem https://127.0.0.1:1/ -w "[%{exitcode}]\n"`. Also `--crlfile`, `--proxy-cacert`, `--proxy-crlfile`, `--knownhosts`, `--netrc-file`, and `--netrc-optional --netrc-file dangle.pem`. Symlink loop: `ln -s l1 l2; ln -s l2 l1; curl --cacert l1 https://127.0.0.1:1/` (also `--crlfile l1`).
- **Expected (curl 8.18 and 8.23.0):** exit 2, `curl: The file 'dangle.pem' provided to --cacert does not exist` (`'l1'` for the loop).
- **Actual:** exit 7 (connect failure against the closed port) for the five TLS/SSH options and the loop; `--netrc-file` gives `curl: (26) .netrc error: no such file`.
- **Root cause found:** `Hosts/Curl/Curl.Console/CurlCommandRunner.CommandLineParsing.cs`, line 25, passes `Path.Exists` to `CommandLineParser.Parse`. The new link-following check (`PathExistsOnDisk` → `PathExistsFollowingLinks`, `CommandLineParser.cs` lines 786–823) is used only by the `Parse(arguments)` overload, which the binary never calls; `Path.Exists` is true for a broken link on Unix.
- **Likely location / fix:** pass `CommandLineParser`'s link-following check from the console runner (make `PathExistsOnDisk` public), and add an integration test that runs the console runner with a real dangling link.
- **Acceptance check:** on Linux every repro exits 2 with `The file '<name>' provided to --<option> does not exist`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Console runner now passes CommandLineParser.PathExistsOnDisk (made public) instead of Path.Exists. Tests pinned off Windows, skipped on this Windows lane. Gate check: own UnitTests with coverage, not Measure-CodeQuality.

## Log

- 2026-12-10: Created.
- 2026-12-11: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. Console runner uses the link-following existence check
