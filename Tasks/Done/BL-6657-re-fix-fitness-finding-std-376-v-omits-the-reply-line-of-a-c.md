---
id: BL-6657
title: Re-fix fitness finding STD-376: -v omits the reply line of a CONNECT response whose first line is not a valid status line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd376Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6657 â€” Re-fix fitness finding STD-376: -v omits the reply line of a CONNECT response whose first line is not a valid status line

## Goal

STD-376 from the outside fitness review of 2026-12-10T1200 still reproduces in part (PARTLY FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: -v omits the reply line of a CONNECT response whose first line is not a valid status line. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-376`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-376` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP proxy CONNECT · **Platforms:** Windows, Linux
- **Fixed part:** all five modes now exit 8 with `Invalid response header`.
- **Mock proxy:** answers CONNECT with one of `SSH-2.0-OpenSSH\r\n`, `garbage line\r\n\r\n`, `HTTP/2 200\r\n\r\n`, `HTTP/0.9 200 OK\r\n\r\n`, `HTTP/1.1 2000 OK\r\n\r\n`, then closes.
- **Repro:** `curl -v -sS -m 8 -p -x http://127.0.0.1:PX http://garbage.example/ -o out`
- **Expected** (System32, byo-curl 8.23.0): `< garbage line` (or `< SSH-2.0-OpenSSH`, …), then `* Invalid response header`, `curl: (8) Invalid response header`.
- **Actual:** the same without the `< …` line.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs` (`ParseStatusCode`): write the received line as a header-in line before failing.
- **Acceptance check:** for all five modes `-v` has `< <line>` directly before `* Invalid response header`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] for all five modes `-v` has `< <line>` directly before `* Invalid response header`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd376Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: BL-6563 kept the head empty for a first line that is no status line, so -v never wrote it. Fix: HttpProxyTunnelReply.RefusedFirstLine holds the line; ConnectTunnelVerboseLines.ReportReplyFailure writes it as a header-in line before `* Invalid response header`. Head (so -D, header size) stays empty, as before. Test: FitnessStd376Tests five modes; Curl.Networking.UnitTests green (5700). Not verified: no curl 8.23.0 run, relied on the finding; coverage not measured; no ADR.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 383acd86 27359f12 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. -v writes the first line of a CONNECT reply that is no status line before Invalid response header
