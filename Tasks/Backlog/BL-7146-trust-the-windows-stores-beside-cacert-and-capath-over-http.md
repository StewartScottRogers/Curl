---
id: BL-7146
title: Trust the Windows stores beside --cacert and --capath over HTTP/3 when --ca-native is given
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/QuicDialer.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7146 — Trust the Windows stores beside --cacert and --capath over HTTP/3 when --ca-native is given

## Goal

`--ca-native` over HTTP/3 on Windows adds the Windows stores to `--cacert` and `--capath`, as curl 8.24.0 does.

## Context

Found in BL-7138, measured on 2026-12-23 on Windows with curl 8.24.0 and `--http3-only`: with `--ca-native` curl names and trusts both the
Windows stores and the file or directory given. Curl uses only one of them.

## Acceptance criteria

- [ ] `--ca-native` with `--cacert`, and with `--capath`, accepts a server under either source, pinned by unit tests.
- [ ] A certificate under neither source is still refused.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-23: Created.
