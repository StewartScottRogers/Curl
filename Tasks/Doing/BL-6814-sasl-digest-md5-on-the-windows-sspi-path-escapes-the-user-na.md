---
id: BL-6814
title: SASL DIGEST-MD5 on the Windows SSPI path escapes the user name and realm, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/SaslDigestMd5.cs, Security/Authentication/Curl.Authentication.UnitTests/SaslDigestMd5Tests.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6814 — SASL DIGEST-MD5 on the Windows SSPI path escapes the user name and realm, as curl 8.24.0

## Goal

On Windows (the SSPI path), SASL DIGEST-MD5 backslash-escapes a double quote and a backslash in the user name and realm, and fails with exit 94 for a DEL (0x7f) in either, as the Schannel curl 8.24.0 does.

## Context

Found by BL-6785 and BL-6809. Probed 2026-12-16 with the Git for Windows 2.98.0-rc2 ucrt64 curl.exe (8.24.0, Schannel) and this repository's curl.exe over a scripted SMTP server (`--login-options AUTH=DIGEST-MD5 -u USER:pw`). lib/vauth/digest_sspi.c builds no message (Windows SSPI does), so the bytes are measured, not read. Real: `us"er` sends `username="us\"er"`; `dom"ain\us"er` sends `username="us\"er",realm="dom\"ain"`; `a\b\c` sends `username="b\\c",realm="a"`; `d/x\"y` sends `username="\"y",realm="d/x"`. The response hash covers the raw (unescaped) names (checked by recomputing MD5). Curl's SaslDigestMd5.AnswerAsSspi sent them unescaped. A DEL in the user or the domain gives exit 94 with no answer sent; a TAB-like control byte below space exits 43 in both; a non-ASCII byte is the same in both. DigestQuoting.QuoteAsSspi already does this escaping for HTTP Digest (BL-3606).

## Acceptance criteria

- [ ] AnswerAsSspi sends the user name and realm through DigestQuoting.QuoteAsSspi and hashes them as given.
- [ ] AnswerAsSspi answers null (exit 94) when the user or the domain holds DEL (0x7f).
- [ ] Focused unit tests in Curl.Authentication.UnitTests pin the four probed answers above and the DEL case.
- [ ] `dotnet build` is clean, the Authentication fast tests and Conformance/Harness tests are green and Measure-CodeQuality reports no member outside the four gates for Curl.Authentication.UnitLibrary.
## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 3f25595c fe6cd42d 864c4935 db5d4dc7.
