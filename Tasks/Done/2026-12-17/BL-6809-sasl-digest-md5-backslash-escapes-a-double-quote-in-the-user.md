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
completed: 2026-12-16
---
# BL-6809 — SASL DIGEST-MD5 backslash-escapes a double quote in the user name, as curl 8.24.0

## Goal

SASL DIGEST-MD5 writes `username="us\"er"` for a user name holding a double quote, as curl 8.24.0.

## Context

Filed by BL-6785 (ADR-1641 step 3). `DigestQuoting` handles HTTP Digest (BL-6778); upstream SASL DIGEST-MD5 also quotes through `auth_digest_string_quoted`. Measured 2026-12-16 (script SMTP server, `--login-options AUTH=DIGEST-MD5 -u 'us"er:pw'`): the decoded client answer in curl 8.24.0 is `username="us\"er",realm="",nonce="abc",digest-uri="smtp/127.0.0.1",...`; Curl sends `username="us"er"`. A backslash splits user and realm identically in both; a non-ASCII name goes as raw UTF-8 in both; a TAB in the name exits 43 in both. See `SaslDigestMd5.cs` (and `LdapDigestMd5Bind.cs` for its realm and name).

## Acceptance criteria

- [x] The decoded answer for `us"er` equals the curl 8.24.0 one apart from cnonce and response.
- [x] A focused unit test in Curl.Authentication.UnitTests pins it.
- [x] `dotnet build` is clean, `dotnet test --filter "TestCategory!=Integration"` is green and `Measure-CodeQuality.ps1` on each changed library reports no member outside the four gates.

## Notes

Re-measured against the lane build: the escaping of a double quote and backslash was already in place since 2026-10-21 (32d656e612) and test AnswerAsCurl_QuoteInUserAndRealm_HashedAsGivenAndSentEscaped pins `us\"er`; the Windows Schannel build answers through SSPI (AnswerAsSspi), which the measured OpenSSL format is not. What curl 8.24.0 adds in digest.c is %XX for a byte below space or 0x7f, now through DigestQuoting.Quote (as HTTP Digest, BL-6778) for the user name, realm, nonce and digest URI; test AnswerAsCurl_ControlCharacterInUserAndNonce_SentAsPercentAndTwoHexDigits pins it. LdapDigestMd5Bind keeps its own quoting (not curl's SASL code). Quality measured from Curl.Authentication.UnitTests only (-SkipTestRun; the whole run stalled on Curl.Conformance.Extended.UnitTests): 0 failing members.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 05fc154a c5377375 5f6ca825.
- 2026-12-16: Doing -> Done. SASL DIGEST-MD5 now quotes through DigestQuoting.Quote as curl 8.24.0 (control bytes as %XX); quote and backslash already escaped
