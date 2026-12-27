---
id: BL-7414
title: End a malformed TLS message after the handshake with curl's exit 35 on Windows
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamConnection.cs]
requirement: none
created: 2026-12-26
completed:
---
# BL-7414 — End a malformed TLS message after the handshake with curl's exit 35 on Windows

## Goal

On the Schannel build, a malformed TLS 1.3 message that arrives after the handshake ends with curl's exit code and text.

## Context

Measured by session lane 6 on 2026-12-26 during BL-7346 on Windows 11, with `C:\Windows\System32\curl.exe` 8.23.0 and a server on the same computer that sends one malformed message right after its Finished. `-v` changes nothing.

| Message | curl 8.23.0 | Curl |
| --- | --- | --- |
| NewSessionTicket of 100 or 3 zeros, CertificateRequest of zeros, one cut short | exit 35, `schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid` | exit 56, `schannel: failed to read data from server: SEC_E_INVALID_TOKEN (0x80090308) - The token supplied to the function is invalid` |
| empty CertificateRequest | exit 35, `... SEC_E_INVALID_PARAMETER (0x8009035d) - One or more of the parameters passed to the function was invalid.` | exit 56, `Failure when receiving data from the peer` |
| empty CertificateRequest during the handshake | exit 35, `... SEC_E_INVALID_PARAMETER (0x8009035d) - ...` | exit 35, `schannel: failed to receive handshake, SSL/TLS connection failed` |

curl hands such a message back to `InitializeSecurityContext`, so its failure is one of the handshake. Only a hostile or broken server sends these. ADR-1967 has the messages.

## Acceptance criteria

- [ ] Each row ends with curl's exit code and text on the Schannel build, measured again first, or an ADR says why not.
- [ ] A focused unit test in `Curl.Networking.UnitTests` pins each corrected text (ADR-0482) and is platform-neutral.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

## Log

- 2026-12-26: Created.
- 2026-12-26: Backlog -> Doing. Criteria at claim: e4fe6183 6a83c5ac c271975f.
