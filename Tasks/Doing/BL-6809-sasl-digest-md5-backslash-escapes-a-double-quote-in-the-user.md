---
id: BL-6809
title: SASL DIGEST-MD5 backslash-escapes a double quote in the user name, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/SaslDigestMd5.cs]
requirement: none
created: 2026-12-16
completed:
---
# BL-6809 — SASL DIGEST-MD5 backslash-escapes a double quote in the user name, as curl 8.24.0

## Goal

SASL DIGEST-MD5 writes `username="us\"er"` for a user name holding a double quote, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). `DigestQuoting` handles HTTP Digest (BL-6778); upstream SASL DIGEST-MD5 also quotes through `auth_digest_string_quoted`. Measured 2026-12-16 (script SMTP server, `--login-options AUTH=DIGEST-MD5 -u 'us"er:pw'`): the decoded client answer in curl 8.24.0 is `username="us\"er",realm="",nonce="abc",digest-uri="smtp/127.0.0.1",...`; Curl sends `username="us"er"`. A backslash splits user and realm identically in both; a non-ASCII name goes as raw UTF-8 in both; a TAB in the name exits 43 in both. See `SaslDigestMd5.cs` (and `LdapDigestMd5Bind.cs` for its realm and name).

## Acceptance criteria

- [ ] The decoded answer for `us"er` equals the curl 8.24.0 one apart from cnonce and response.
- [ ] A focused unit test in Curl.Authentication.UnitTests pins it.
- [ ] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 05fc154a c5377375 5f6ca825.
