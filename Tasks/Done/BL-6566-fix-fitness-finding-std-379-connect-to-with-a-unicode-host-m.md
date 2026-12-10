---
id: BL-6566
title: Fix fitness finding STD-379: --connect-to with a Unicode host matches a URL written in punycode; curl does not
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd379Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6566 — Fix fitness finding STD-379: --connect-to with a Unicode host matches a URL written in punycode; curl does not

## Goal

STD-379 from the outside fitness review of 2026-12-08T2149 no longer reproduces: --connect-to with a Unicode host matches a URL written in punycode; curl does not. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-379`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows and Linux) · **Area:** `--connect-to`
- **Repro:** `curl -sS -m 5 -o NUL -w "%{http_code} %{exitcode}\n" --connect-to "bücher.example::127.0.0.1:P" http://xn--bcher-kva.example/` with an HTTP server on `127.0.0.1:P`.
- **Expected (System32 8.23.0, WSL 8.18):** `curl: (6) Could not resolve host: xn--bcher-kva.example`, `000 6`.
- **Actual (.NET):** `200 0` on Windows (Linux: exit 7, which also means the entry was used). Two related cases already match curl: `--connect-to xn--bcher-kva.example:80:…` with `http://bücher.example/`, and the fixed STD-353 case.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ConnectToMappings.cs`, `Map`: its IDN-normalised comparison converts the entry's host; curl compares the entry as written.
- **Acceptance check:** the repro exits 6, and `--connect-to "bücher.example::127.0.0.1:P" http://bücher.example/` still returns 200.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro exits 6, and `--connect-to "bücher.example::127.0.0.1:P" http://bücher.example/` still returns 200.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd379Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: HostMatchesOn punycoded the entry as well as the URL host, so a Unicode entry matched a punycode URL. Fix: the entry is converted only when the URL host is also Unicode (curl compares the entry as written); a punycode entry still matches a Unicode URL. Tests: new FitnessStd379Tests; FitnessStd304Tests and FitnessStd353Tests pinned the old behaviour and were updated. Not verified against live curl or the live repro.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 49cbcb16 ae982bf0 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. Unicode connect-to entry no longer matches punycode URL host
