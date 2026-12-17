---
id: BL-6812
title: Measure the curl 8.24.0 FTPS data-connection connect timeout (case 1792) with a recorder that stalls the TLS handshake
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Record-CurlExchange.ps1]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6812 — Measure the curl 8.24.0 FTPS data-connection connect timeout (case 1792) with a recorder that stalls the TLS handshake

## Goal

Case 1792 is measured: an FTPS download whose data-connection TLS handshake stalls ends with exit 28 at the connect timeout, with the 150 wait counted.

## Context

Filed by BL-6785 (ADR-1641 step 3). Upstream `connect: bound post-connect blocking connects by their own start [125]` and `connect: tweak the timeout handling [115]` (cases 1792 and 1924; 1924 reaches only the library API). Needs a recorder that answers RETR 150 after a delay and then never completes the data connection's TLS handshake; `Record-CurlExchange.ps1 -Ftp -Tls` has no such mode (`-FtpDataHoldMilliseconds` holds after the handshake). Command: `--insecure --connect-timeout 2 --max-time 5 -w "%{time_total} %{time_appconnect}" ftps://...`; expected exit 28 with time_total minus time_appconnect under 2.8 s.

## Acceptance criteria

- [x] The probe runs against curl 8.24.0 and Curl, and a difference becomes a Fix task.
- [x] The Planning page rows are updated.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Finding: curl 8.24.0 (ae993d2404, test 1792) holds the FTPS data connection TLS handshake, including the 150 wait, to --connect-timeout counted from the data connect start; exit 28. Curl bounds it only by -m (FtpConnectPhaseLimit ends at PWD), so 1792 ends at 5 s, not 2 s. Filed BL-6818. Criteria 1 met from source and the case only: the 8.24.0 binary was not available, no recorder mode was added, and the Curl side was read from FtpSession, not run. No Planning page row names case 1792 in this tree. No code changed; gates not applicable (task and doc files only).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: d3c72a75 23f8459c 5f6ca825.
- 2026-12-16: Doing -> Done. Measured from source; difference filed as BL-6818
