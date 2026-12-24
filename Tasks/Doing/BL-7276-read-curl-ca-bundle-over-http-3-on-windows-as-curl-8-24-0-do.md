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
completed:
---
# BL-7276 — Read CURL_CA_BUNDLE over HTTP/3 on Windows as curl 8.24.0 does

## Goal

Over HTTP/3 on Windows `CURL_CA_BUNDLE` names the CA file, as in curl 8.24.0.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7146 (ADR-1867) on Windows with curl 8.24.0 and `--http3-only`: `CURL_CA_BUNDLE=root.pem` accepts a server under that root and refuses a public one (60), and with `--ca-native` accepts both. Read, not run: Curl reads the variable on Linux and macOS only (`CaCertificateEnvironment`), so it is expected to refuse the first and accept the public one. Over TCP the Schannel build reads none, and `--http3` falls back to TCP. `SSL_CERT_FILE` and `SSL_CERT_DIR` were not measured there.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows for `CURL_CA_BUNDLE`, `SSL_CERT_FILE` and `SSL_CERT_DIR` with `--http3-only` and `--http3`, and an ADR names the cases.
- [ ] Curl gives the same exit codes over HTTP/3, and over TCP still reads none of them, pinned by unit tests.
- [ ] `--ai-help` says what is read on Windows.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 1a70a30c bad61d14 1d7d2e03 c271975f.
