---
id: BL-6251
title: Windows: -k --ssl-auto-client-cert against a server that refuses the certificate prints the SEC_E_ILLEGAL_MESSAGE read text, as curl 8.23.0 does
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Curl.Networking.UnitTests/TlsAutoClientCertificateInsecureRefusalTextTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6251 — Windows: -k --ssl-auto-client-cert against a server that refuses the certificate prints the SEC_E_ILLEGAL_MESSAGE read text, as curl 8.23.0 does

## Goal

On Windows, `curl -k --ssl-auto-client-cert` against a TLS 1.3 server that refuses the certificate
Curl presents prints the same text curl 8.23.0 (Schannel) prints, with exit 56.

## Context

This is a follow-up to BL-6213 (fitness finding STD-253, commit range ending `30308dc5dd`).
BL-6213 measured curl 8.23.0 (Git for Windows,
`%LOCALAPPDATA%\Curl\reference\PortableGit-2.56.1.2\ucrt64\bin\curl.exe`) against WSL
`openssl s_server -tls1_3 -Verify 1`.

- **When the server certificate is verified,** curl prints `curl: (56) Recv failure: Connection
  was aborted`.
- **With `-k`,** curl prints the `SEC_E_ILLEGAL_MESSAGE` read text that STD-192 pinned.

BL-6213 picks the text with a `peerVerified` flag in `TlsFailureMessages.cs`. That flag is true
unless `--insecure`.

The gap is in one case: `-k --ssl-auto-client-cert`, where a server refuses the certificate Curl
presents. Curl prints the aborted text there, while 8.23.0 prints the `SEC_E_ILLEGAL_MESSAGE` text.
BL-6213's Notes have the exact commands. The likely cause is that the auto-client-certificate
path reaches the aborted text by a route other than the `peerVerified` flag.

## Acceptance criteria

- [ ] On Windows, re-measure curl 8.23.0 for `-k --ssl-auto-client-cert` against a TLS 1.3 server that requires a client certificate and refuses the one presented, and record the text in Notes.
- [ ] `TlsAutoClientCertificateInsecureRefusalTextTests` pins that text, with exit 56, and the BL-6213 tests in `TlsClientCertificateRequiredReceiveTextTests` still pass.
- [ ] `dotnet build` is clean, and `dotnet test --filter "TestCategory!=Integration"` is green for `Curl.Networking.UnitTests`.

## Notes

## Log

- 2026-12-02: Created.
