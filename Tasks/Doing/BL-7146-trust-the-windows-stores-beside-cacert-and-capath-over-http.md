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

Measured, not started (2026-12-23, lane 3; `handoff/lane-3/trust/win.ref.txt`). With `--ca-native` curl 8.24.0 over HTTP/3 accepts a public server and one under the
`--cacert` or `--capath` root, and refuses one under neither (60). An unusable `--cacert` is then ignored (`error setting certificate verify locations, continuing
anyway`), not exit 77. `--crlfile` applies. Whether curl checks revocation there was not measured, so keep the Windows stores' check (ADR-1781).
Plan: a flag on `ServerCertificateVerification`, set by `QuicDialer`, that puts the file's and directory's roots beside the system store, judged as the OpenSSL
build with the online revocation policy; keep `--ssl-revoke-best-effort` working and do not read `CURL_CA_BUNDLE` there.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: d788ce85 2a396252 c271975f.
