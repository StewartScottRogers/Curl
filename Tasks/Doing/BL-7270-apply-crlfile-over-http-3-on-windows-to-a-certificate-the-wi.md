---
id: BL-7270
title: Apply --crlfile over HTTP/3 on Windows to a certificate the Windows stores trust
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7270 — Apply --crlfile over HTTP/3 on Windows to a certificate the Windows stores trust

## Goal

Over HTTP/3 on Windows `--crlfile` without `--cacert` is applied to the certificate, as in curl 8.24.0.

## Context

Measured by session lane 3 on 2026-12-23 beside BL-7146 (ADR-1867) on Windows with curl 8.24.0 and `--http3-only`: `--ca-native --crlfile <a list of another CA>` refuses a public server with exit 60, which it accepts without the list. Read, not run: `QuicDialer` judges by the Windows stores there, as the Schannel build, which ignores `--crlfile`, so Curl is expected to accept it. The option without `--ca-native` was not measured, and may need a server on this computer whose root the reference curl trusts.

## Acceptance criteria

- [ ] curl 8.24.0 is measured on Windows for `--crlfile` over HTTP/3 with and without `--ca-native`, and an ADR names the cases.
- [ ] Curl gives the same exit codes, pinned by unit tests; over TCP the Schannel build still ignores the option.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 623d0f8e 3db4f83a c271975f.
