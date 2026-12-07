---
id: BL-6497
title: Fix fitness finding STD-342: Windows `-v` with `--pinnedpubkey`: line order and repeats differ from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd342Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6497 — Fix fitness finding STD-342: Windows `-v` with `--pinnedpubkey`: line order and repeats differ from curl

## Goal

STD-342 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `-v` with `--pinnedpubkey`: line order and repeats differ from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-342`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `-v` TLS diagnostics, Windows build
- **Repro:** `curl-port -sv -o NUL --cacert root.pem --pinnedpubkey sha256//<leaf key hash> https://localhost:<p>/` against `openssl s_server` (TLS 1.3), and the same with a wrong hash.
- **Expected (System32 curl 8.23.0):** `*  public key hash: sha256//…` comes before `* schannel: added 1 certificate(s) from CA file 'root.pem'`; the hash line is printed again after each `renegotiating SSL/TLS connection`; with a wrong pin there is no "added" line.
- **Actual:** the hash line comes after "added … from CA file" and after "connection hostname … validated"; it is not repeated; with a wrong pin "added 1 certificate(s)" is printed.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs`, and the pin step in `ServerCertificateVerification` (`JudgesPinnedPublicKeyBeforeVerification`).
- **Acceptance check:** the `-v` lines of both repros appear in curl's order.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the `-v` lines of both repros appear in curl's order.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd342Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 19e001ca 657152f3 06ae493a efc6e1b7.
