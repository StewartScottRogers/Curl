---
id: BL-6638
title: Fix fitness finding STD-408: Windows hand-built route: a TLS 1.3 server that requires a client certificate, when none is sent, gives a socket error text instead of curl's Schannel text
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd408Tests.cs]
requirement: none
created: 2026-12-10
completed:
---
# BL-6638 â€” Fix fitness finding STD-408: Windows hand-built route: a TLS 1.3 server that requires a client certificate, when none is sent, gives a socket error text instead of curl's Schannel text

## Goal

STD-408 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows hand-built route: a TLS 1.3 server that requires a client certificate, when none is sent, gives a socket error text instead of curl's Schannel text. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-408`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (text; exit 56 matches) · **Confidence:** Confirmed · **Area:** TLS errors · **Platforms:** Windows
- **Server:** `openssl s_server -quiet -www -accept 127.0.0.1:P -cert ok.pem -key leaf.key -cert_chain int.pem -Verify 1 -CAfile chain.pem`
- **Repro:** `curl -sS -o NUL --cacert root.pem https://localhost:P/` and `curl -sS -o NUL --proxy-cacert root.pem -x https://localhost:P http://t.invalid/`
- **Expected:** `curl: (56) schannel: failed to read data from server: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.`
- **Actual:** `curl: (56) Recv failure: Connection was aborted`. The `-k` and `--ssl-no-revoke` routes match.
- **Likely location:** the hand-built read path surfaces the post-handshake certificate_required alert as `SocketError.ConnectionAborted` (`TlsFailureMessages.cs` ~line 257).
- **Acceptance check:** both repros print curl's line.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] both repros print curl's line.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd408Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: e3575c7e 58ab12b7 06ae493a efc6e1b7.
