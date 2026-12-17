---
id: BL-6818
title: FTPS and FTP data connection: hold the TLS handshake and the 150 wait to --connect-timeout, counted from the data connect start, as curl 8.24.0 (case 1792)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpDataConnectLimit.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/Bl6818DataConnectTimeoutTests.cs, Conformance/Harness/Curl.Conformance.UnitTests/PassingUpstreamCases.txt]
requirement: none
created: 2026-12-16
completed:
---
# BL-6818 — FTPS and FTP data connection: hold the TLS handshake and the 150 wait to --connect-timeout, counted from the data connect start, as curl 8.24.0 (case 1792)

## Goal

A passive data connection whose TLS handshake (or 150 wait) stalls ends with exit 28 at --connect-timeout, counted from the start of that data connect, instead of waiting for --max-time or forever.

## Context

Measured by BL-6812 from source (curl 8.24.0 commit ae993d2404 "connect: bound post-connect blocking connects by their own start", verified in test 1792; the 8.24.0 binary was not available). curl records the first Curl_conn_connect call per data socket and holds the blocking connect to the connect timeout from it, after MSTATE_DO; a new data connection gets a new timeout.

Curl: FtpConnectPhaseLimit ends at PWD; FtpSession.DialDataAsync starts the data TLS handshake (StartDataHandshake) with context.CancellationToken only, and SecureDataConnectionAsync awaits it after the transfer command's 150, so only -m bounds it. Case 1792 (DELAY RETR 1, STALLDATA, --connect-timeout 2 --max-time 5, exit 28, time_total minus time_appconnect under 2.8 s) therefore ends at about 5 s, or never without -m. Exit code 28 matches; the timing and the no -m case do not. Message wording after the timeout is unmeasured: use Operation timed out as FtpConnectPhaseLimit does unless 8.24.0 is measured.

Plan: a FtpDataConnectLimit like FtpConnectPhaseLimit started in DialDataAsync, its token handed to StartDataHandshake and the wait for the transfer reply; on expiry return its Failure. Unit test with a stand-in TLS provider that never completes and a fake TimeProvider, 150 delayed 1 s, limit 2 s: failure at 2 s. Then add case 1792 to the ratchet if it passes.

## Acceptance criteria

- [ ] A unit test with a never-completing stand-in TLS provider and a fake clock ends the transfer with exit 28 at --connect-timeout counted from the data connect start, including a 1 s wait for the 150.
- [ ] A data handshake that completes inside the limit is unaffected; a plain (non-TLS) passive transfer is unchanged.
- [ ] Upstream case 1792 is added to the ratchet if it passes; the FTP and Conformance harness fast tests are green and Measure-CodeQuality.ps1 on the FTP library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: aa1f1940 f28d5200 4dd77a84.
