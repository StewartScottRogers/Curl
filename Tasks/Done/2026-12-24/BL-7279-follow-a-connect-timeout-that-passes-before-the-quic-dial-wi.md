---
id: BL-7279
title: Follow a connect timeout that passes before the QUIC dial with curl's Trying and Failed to connect lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectTimeout.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7279 — Follow a connect timeout that passes before the QUIC dial with curl's Trying and Failed to connect lines

## Goal

A `--connect-timeout` that passes before the QUIC dial starts gives curl's `-v` lines.

## Context

Measured by BL-7130 on Windows, 2026-12-23, `--http3-only -sSv -k --connect-timeout 0.001`: curl prints `Trying`, `Connection timeout after 1 ms`, `Failed to connect to ... after 1 ms: Timeout was reached`. Curl prints only `Connection timeout after 25 ms`. Read, not measured: the connector ends it before `QuicDialer` is reached.

## Acceptance criteria

- [x] A unit test pins the lines for a limit spent before the dial.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Commit 687796d4ee. With `--connect-timeout` or `-m` spent before the dial, `-v` now has `Trying`, `Connection timeout after N ms` and `Failed to connect to`, and `--http3` adds `Connection time-out` (ADR-1851 amended).
- Causes: the dialer returned before naming an address, the resolver refused a cancelled token for a host that needs no look-up, and `PoolingConnector` threw on one before asking the connector. The last was found by running the built curl.
- The new tests failed with the old behaviour, except the two for `PoolingConnector` and a caller's own cancellation, which were not run against it.
- Built curl matches curl 8.24.0 on Windows and Linux. On Linux curl often adds an `ngtcp2_conn_handle_expiry` line, and gives it as the error, when its handshake has begun within the limit; that depends on timing and Curl does not copy it here.
- A name that needs a real look-up is still timed out in the look-up.
- Windows after the last rebase: Networking 6809, Http 3450, Console 3983, Conformance 4712 passed.
- Linux: WSL has no .NET SDK, so the tests ran in the local image `mcr.microsoft.com/dotnet/sdk:10.0`: Http 3468 and Quic 549 passed; Networking 6764 passed and 2 failed (`FindViolation_OpenSslBuildSmtpUtf8Mailbox...`, `MapOpenSsl30Code` in the container's OpenSSL, not this change).
- Gates: every member this task changed is at 100% lines and branches, complexity at most 10, measured from the Networking and Http unit tests alone. That run lists 7 Networking and 4 Http members this task did not change; other projects' tests cover those, and CI's whole-solution quality job passed at 4e59814ea4, before this commit.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 5b083085 c271975f.
- 2026-12-24: Doing -> Done. CI run 51556096224 passed
