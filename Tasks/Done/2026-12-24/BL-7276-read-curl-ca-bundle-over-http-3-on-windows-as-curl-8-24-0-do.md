---
id: BL-7276
title: Read CURL_CA_BUNDLE over HTTP/3 on Windows as curl 8.24.0 does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7276 — Read CURL_CA_BUNDLE over HTTP/3 on Windows as curl 8.24.0 does

## Goal

Over HTTP/3 on Windows `CURL_CA_BUNDLE` names the CA file, as in curl 8.24.0.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7146 (ADR-1867) on Windows with curl 8.24.0 and `--http3-only`: `CURL_CA_BUNDLE=root.pem` accepts a server under that root and refuses a public one (60), and with `--ca-native` accepts both. Read, not run: Curl reads the variable on Linux and macOS only (`CaCertificateEnvironment`), so it is expected to refuse the first and accept the public one. Over TCP the Schannel build reads none, and `--http3` falls back to TCP. `SSL_CERT_FILE` and `SSL_CERT_DIR` were not measured there.

## Acceptance criteria

- [x] curl 8.24.0 is measured on Windows for `CURL_CA_BUNDLE`, `SSL_CERT_FILE` and `SSL_CERT_DIR` with `--http3-only` and `--http3`, and an ADR names the cases.
- [x] Curl gives the same exit codes over HTTP/3, and over TCP still reads none of them, pinned by unit tests.
- [x] `--ai-help` says what is read on Windows.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Fixed by commit b5d29354ec; decision and every measured case in ADR-1896. Cause: `CaCertificateEnvironment` read the variables off Windows
  only. It now reads them there too, for HTTP/3 connections alone, by the same rules.
- Compared with curl 8.24.0 on 40 command lines against servers on this computer: the exit codes are equal for both private roots over
  HTTP/3. Over TCP Curl still reads none, the fallback of `--http3` included, where curl's LibreSSL build does.
- Not measured: a server the Windows stores trust other than the self-signed one of the follow-up task.

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 1a70a30c bad61d14 1d7d2e03 c271975f.
- 2026-12-24: Doing -> Done. CI run 51589185570 passed
