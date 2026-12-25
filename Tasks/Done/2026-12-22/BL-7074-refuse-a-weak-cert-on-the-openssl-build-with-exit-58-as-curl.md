---
id: BL-7074
title: Refuse a weak --cert on the OpenSSL build with exit 58, as curl does
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-22
---
# BL-7074 — Refuse a weak --cert on the OpenSSL build with exit 58, as curl does

## Goal

A client certificate below OpenSSL's security level is refused with curl's exit code and text.

## Context

Left over from BL-6975 (ADR-1684), which did this for server chains. curl 8.24.0 exits 58 (`ee key too small`) for a 1024-bit `--cert`; SHA-1 client certificates still need measuring.

## Acceptance criteria

- [x] A 1024-bit RSA `--cert` exits 58 with curl's text, a SHA-1 one gives what curl 8.24.0 was measured to give, and `@SECLEVEL=0` accepts both.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (lane 2): commit "feat(tls): BL-7074 hold the --cert keys to OpenSSL's security level", ADR-1734.
  - Cause: `ClientCertificateLoader` never judged a key; only server chains were held to the level (ADR-1684).
  - Measured on Linux: 68 command lines through curl 8.24.0 (OpenSSL 4.1.1) and a self-contained Linux publish of Curl gave the same stderr
    and exit code: key types, PEM, DER and PKCS#12, TLS 1.2 and 1.3, `@SECLEVEL=`, an HTTPS proxy, and HTTP/3 failures before the handshake.
  - curl accepts a SHA-1 `--cert`; curl 8.18.0 on OpenSSL 3.5.5 refuses one that is not self-signed. ADR-1734 records both.
  - Also fixed: every `--cert` failure over HTTP/3 now reports curl's "Failed to connect to" line.
  - Tested on Windows: Tls 1401, Networking 6277, Quic 545, Console 3895, Conformance 4710 passed. The unit tests were not run on Linux.
    Gates: every changed member is inside; the gates box waits for CI's quality job, because three members this task did not touch show
    short of coverage when only those five projects run (`DohDnsResolver.ForwardsThroughProxy`, `ConnectionCache.CloseIdleToMakeRoomAsync`,
    `Http2ProxyTunnelConnection.HandleFramePastCoveringGoAwayAsync`).
  - Not measured: a server that asks over HTTP/3 for a PKCS#12 certificate with a weak issuer.
## Log

- 2026-12-22: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: c9b7515e c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
