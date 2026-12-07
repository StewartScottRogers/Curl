---
id: BL-6498
title: Fix fitness finding STD-343: Windows `-v` omits the server close_notify lines on TLS 1.2 and on the `--cacert` revocation path
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6498 — Fix fitness finding STD-343: Windows `-v` omits the server close_notify lines on TLS 1.2 and on the `--cacert` revocation path

## Goal

STD-343 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `-v` omits the server close_notify lines on TLS 1.2 and on the `--cacert` revocation path. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-343`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** `-v` diagnostics, Windows build
- **Repro:** `curl-port -sv -o NUL --cacert root.pem https://localhost:<p>/` against `openssl s_server -www -tls1_2` (which sends close_notify after the page); also with `-k`.
- **Expected (System32 curl 8.23.0):** `* schannel: server close notification received (close_notify)`, then `* schannel: server indicated shutdown in a prior call` and `{ [0 bytes data]`.
- **Actual:** the lines are absent (with `-k`, the first and third are absent). A TLS 1.3 server with `--ssl-no-revoke` matches.
- **Acceptance check:** the `-v` output of both forms contains the same three lines as curl's.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the `-v` output of both forms contains the same three lines as curl's.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: b097eed3 541ea863 06ae493a efc6e1b7.
