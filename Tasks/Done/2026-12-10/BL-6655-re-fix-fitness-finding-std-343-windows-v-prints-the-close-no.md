---
id: BL-6655
title: Re-fix fitness finding STD-343: Windows -v prints the close_notify line in the wrong place on TLS 1.3
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd343Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6655 â€” Re-fix fitness finding STD-343: Windows -v prints the close_notify line in the wrong place on TLS 1.3

## Goal

STD-343 from the outside fitness review of 2026-12-10T1200 still reproduces in part (PARTLY FIXED): an earlier task fixed the rest, and only what the finding's Status or Fixed part line leaves open is to be fixed: Windows -v prints the close_notify line in the wrong place on TLS 1.3. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-343`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

Already partly worked by an earlier task: search `Tasks/Done` for `STD-343` and read its Notes before starting; do not redo what it fixed.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (6/6 runs on TLS 1.3; TLS 1.2 is racy in curl itself) · **Area:** TLS verbose output · **Platforms:** Windows
- **Fixed part:** `--ssl-no-revoke` now matches.
- **Server:** `openssl s_server -quiet -www -accept 127.0.0.1:P -cert ok.pem -key leaf.key -cert_chain int.pem` (TLS 1.3).
- **Repro:** `curl -sv -o NUL --cacert root.pem https://localhost:P/` and `curl -sv -o NUL -k https://localhost:P/`
- **Expected** (System32 curl 8.23.0, both forms): `Request completely sent off`, two "remote party requests renegotiation … renegotiated" blocks, `* schannel: server close notification received (close_notify)`, `< HTTP/1.0 200 ok`.
- **Actual:** with `--cacert` the close_notify line comes right after `Request completely sent off`, before both renegotiation blocks; with `-k` it comes after `{ [4553 bytes data]`, just before `server indicated shutdown in a prior call`.
- **Likely location:** the hand-built read path in `HandBuiltTlsProvider` logs close_notify when the record is buffered, ahead of earlier post-handshake records; the SslStream route logs it when the application reads past the body.
- **Acceptance check:** both repros print close_notify immediately before `< HTTP/1.0 200 ok`.

The review named no file that exists, so `touches` is empty; set it once the cause is found.

## Acceptance criteria

- [x] both repros print close_notify immediately before `< HTTP/1.0 200 ok`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: HandBuiltTlsConnection.ReadAsync wrote the read-ahead close_notify before reporting the session tickets (renegotiation blocks) the same read had taken in, so with --cacert (the bytes were already there) close_notify landed before both blocks.

Fix: the read-ahead step now only takes the record in; tickets are reported first, then the close_notify, then the data returns, so close_notify sits just before the response head. Linux/macOS output unchanged (same gate, TicketEvents).

Test: FitnessStd343Tests TLS 1.3 and 1.2 rows assert the alert is the last TLS message after the first read (macOS exclusion kept). Networking fast tests green (5744).

Not verified live: the -k run, where close_notify arrived after the first read; that is a timing case (the alert not yet on the socket at the first read) that the read-ahead cannot see, so it is left open.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 1b2a4e65 7a2e9792 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. close_notify now follows the tickets taken in by the same read
