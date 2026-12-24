---
id: BL-7271
title: Measure the exit 56 message when an FTPS data connection is dropped without close_notify
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary]
requirement: none
created: 2026-12-23
completed:
---
# BL-7271 — Measure the exit 56 message when an FTPS data connection is dropped without close_notify

## Goal

A dropped FTPS data connection prints what the platform's curl prints.

## Context

Found in BL-7253. Measured: the server sent a 14-byte file over `PROT P`, never sent `close_notify` and dropped both connections after 5 s
(`Record-CurlExchange.ps1 -Ftp -FtpDataKeepOpen`, `--ssl-reqd -k`). Both exit 56. curl 8.24.0 (LibreSSL) prints `curl: (56) Connection closed
abruptly`; Curl prints `curl: (56) Failure when receiving data from the peer`. Not measured: the Windows Schannel curl or the OpenSSL build.

## Acceptance criteria

- [ ] Notes state what the Schannel and OpenSSL curl print here, measured, and Curl prints the same per platform, pinned by a test.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 7a80f150.
