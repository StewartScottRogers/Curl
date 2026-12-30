---
id: BL-7638
title: Keep a response waiting behind a failed send after a TLS 1.2 certificate request with --cert from a file
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs, Transfer/Networking/Curl.Networking.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpEarlyResponseConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Record-CurlExchange.ps1]
requirement: none
created: 2026-12-29
completed: 2026-12-30
---
# BL-7638 — Keep a response waiting behind a failed send after a TLS 1.2 certificate request with --cert from a file

## Goal

A response the server sent before it reset the connection is delivered after a failed upload write, as in v1.0.0.

## Context

Regression from BL-7630, found by review: after a write meets a socket error on a TLS 1.2 connection whose server asked for a
client certificate, `HandBuiltTlsConnection.ReadAsync` throws before looking at the stream, so an early `413` followed by a reset
is lost (exit 56, no response). See `HttpEarlyResponseConnection.IsStoppedAfterFailedWriteAsync` and `SslStreamConnection`.

## Acceptance criteria

- [x] A unit test with a response waiting behind the failed write reads that response.
- [x] An alert, reset or bare end met after the failed send still fails plainly, so a failed head send stays exit 55.
- [x] A failed body write with no response waiting ends as the send failure, or the Notes say why not.
- [x] curl 8.24.0 is measured on loopback for an early response and for none, and the Notes give the answers.
- [x] The changed libraries stay inside the four quality gates.

## Notes

Commit: `fix(tls,http): BL-7638 ...`. Cause: BL-7630's `ThrowWhenTheRequestMetReset` failed every read after a failed send before
looking at the stream. Now only a read that finds the alert, a reset or a bare end fails, with `RequestMetResetException` (new, in
Abstractions), and `HttpEarlyResponseConnection` then keeps the failed write as the reason. A second, older cause of the lost `413`:
under `-k` over TLS 1.2 the hand-built client had no read waiting, so a reset discarded the response; it now reads ahead once a
certificate was asked for, as the `SslStream` route does. ADR-1558's BL-7638 addition holds the measurements (no new ADR; 2044 unused).
Measured, curl 8.24.0 and Curl: early `413` then reset, exit 0 with the `413` (30 of 30 each). No response: reset after the head, both
exit 56; reset after 100000 body bytes, curl 55 and Curl 56 (the pending read meets the reset first; also without `--cert`): BL-7643.
A unit test pins exit 55 where the write fails first. `Record-CurlExchange.ps1` gained `-TlsRequestClientCertificate` and
`-ResetWithoutDraining`.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 7f01ea3e 977d980a d0248152 83920249 63188280.
- 2026-12-30: Doing -> Done. CI run 52744836850 passed
