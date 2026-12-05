---
id: BL-6423
title: Windows --ssl-auto-client-cert with --cacert against a client-certificate server: curl refuses, Curl succeeds
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6423 — Windows --ssl-auto-client-cert with --cacert against a client-certificate server: curl refuses, Curl succeeds

## Goal

On Windows, `--ssl-auto-client-cert --cacert ca.crt` against a server that requires a client certificate fails like curl 8.23.0 does, instead of completing the handshake.

## Context

Found on 2026-12-05 while doing BL-6419. Case: `openssl s_server -Verify 1` (client certificate requested, verified against the CA) with a certificate issued by a throwaway CA; run `curl -sS --ssl-no-revoke --ssl-auto-client-cert --cacert ca.crt https://localhost:PORT/` with C:\Windows\System32\curl.exe 8.23.0 (reference) and Curl. Reference: the handshake is rejected (curl exits non-zero; re-measure the exact exit code and text with `Record-CurlExchange.ps1` or a direct run before pinning). Curl: the handshake completes and the transfer succeeds. Start from `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs` and the auto-client-cert route: find what client certificate Curl offers that Schannel in curl does not, or what Schannel's selection refuses. No Python.

## Acceptance criteria

- [ ] The Log records the reference and Curl output for the repro, measured on this machine.
- [ ] Curl's exit code and text match the reference, pinned by a unit test in `Curl.Networking.UnitTests` (Windows-only if platform-specific).
- [ ] `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary` reports 0 failing members.

## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9959e527 fa913ced 4fb8d122.
