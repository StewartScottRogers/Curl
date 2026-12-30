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
completed:
---
# BL-7638 — Keep a response waiting behind a failed send after a TLS 1.2 certificate request with --cert from a file

## Goal

A response the server sent before it reset the connection is delivered after a failed upload write, as in v1.0.0.

## Context

Regression from BL-7630, found by review: after a write meets a socket error on a TLS 1.2 connection whose server asked for a
client certificate, `HandBuiltTlsConnection.ReadAsync` throws before looking at the stream, so an early `413` followed by a reset
is lost (exit 56, no response). See `HttpEarlyResponseConnection.IsStoppedAfterFailedWriteAsync` and `SslStreamConnection`.

## Acceptance criteria

- [ ] A unit test with a response waiting behind the failed write reads that response.
- [ ] An alert, reset or bare end met after the failed send still fails plainly, so a failed head send stays exit 55.
- [ ] A failed body write with no response waiting ends as the send failure, or the Notes say why not.
- [ ] curl 8.24.0 is measured on loopback for an early response and for none, and the Notes give the answers.
- [ ] The changed libraries stay inside the four quality gates.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 7f01ea3e 977d980a d0248152 83920249 63188280.
