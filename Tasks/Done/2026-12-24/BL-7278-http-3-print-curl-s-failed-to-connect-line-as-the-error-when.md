---
id: BL-7278
title: HTTP/3: print curl's Failed to connect line as the error when a silent server ends at the 10 s handshake timeout
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7278 — HTTP/3: print curl's Failed to connect line as the error when a silent server ends at the 10 s handshake timeout

## Goal

HTTP/3 against a silent server without --connect-timeout ends in exit 55 with the same error text as curl 8.24.0.

## Context

Measured by BL-7130 on Windows, 2026-12-23, `--http3-only -sSv -k` against a UDP socket that never answers: curl prints `* ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`, `* Failed to connect to 127.0.0.1:<p> after 10035 ms: Failed sending data to the peer`, `curl: (55) Failed to connect to 127.0.0.1:<p> after 10035 ms: Failed sending data to the peer`. Curl prints the same `-v` lines but `curl: (55) ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT`. Existing tests in `TcpConnectorQuicTests` and `HttpProtocolHandlerTests.Http3` pin the current text.

## Acceptance criteria

- [x] The exit 55 error is the `Failed to connect to` line, pinned by a unit test.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit b816058ebd. Cause: the ngtcp2 expiry text was kept as the error; the exit 55 error is now the `Failed to connect to` line and the expiry stays a `-v` line (ADR-0144 table corrected).
- The two exit 55 tests failed with the old behaviour. Built curl and curl 8.24.0 match against a silent server for 10 s on Windows and Linux.
- Windows after the last rebase: Networking 6809, Http 3450, Console 3983, Conformance 4712 passed.
- Linux: WSL has no .NET SDK, so the tests ran in the local image `mcr.microsoft.com/dotnet/sdk:10.0`: Http 3468 and Quic 549 passed; Networking 6764 passed and 2 failed (`FindViolation_OpenSslBuildSmtpUtf8Mailbox...`, `MapOpenSsl30Code` in the container's OpenSSL, not this change).
- Gates: every member this task changed is at 100% lines and branches, complexity at most 10, measured from the Networking and Http unit tests alone. That run lists 7 Networking and 4 Http members this task did not change; other projects' tests cover those, and CI's whole-solution quality job passed at 4e59814ea4, before this commit.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: d022a8c5 c271975f.
- 2026-12-24: Doing -> Done. CI run 51556096224 passed
