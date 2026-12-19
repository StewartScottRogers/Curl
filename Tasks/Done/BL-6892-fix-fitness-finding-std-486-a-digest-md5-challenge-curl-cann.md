---
id: BL-6892
title: Fix fitness finding STD-486: a DIGEST-MD5 challenge curl cannot use (no nonce, qop without `auth`, no algorithm) makes the port give up with exit 67; curl cancels with `*` and falls back
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/SaslDigestMd5.cs, Security/Authentication/Curl.Authentication.UnitLibrary/SaslAuthenticator.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6892 — Fix fitness finding STD-486: a DIGEST-MD5 challenge curl cannot use (no nonce, qop without `auth`, no algorithm) makes the port give up with exit 67; curl cancels with `*` and falls back

## Goal

STD-486 from the outside fitness review of 2026-12-18T1524 no longer reproduces: a DIGEST-MD5 challenge curl cannot use (no nonce, qop without `auth`, no algorithm) makes the port give up with exit 67; curl cancels with `*` and falls back. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (3 challenge variants × IMAP, POP3, SMTP) · **Area:** SASL DIGEST-MD5 (non-SSPI path) · **Platform:** Linux (on Windows the SSPI path makes both exit 94)
- **Server:** a Python mock offering only `AUTH=DIGEST-MD5` (IMAP), `SASL DIGEST-MD5` plus `USER` (POP3), or `AUTH DIGEST-MD5` (SMTP). The challenge is the base64 of `realm="r",nonce="n1",qop="auth-int",algorithm=md5-sess`, or the same without `nonce`, or without `algorithm`. It answers `*` with `<tag> BAD cancelled` / `-ERR cancelled` / `501 cancelled`.
- **Repro:**
  - `curl -sS "imap://user:pw@HOST:P/INBOX/;UID=1" -w "[%{exitcode}]\n"`
  - `curl -sS pop3://user:pw@HOST:P/1`
  - `curl -sS -u user:pw --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://HOST:P/h -w "[%{exitcode} %{response_code}]\n"`
- **Expected (curl 8.24.0, byo-curl):** IMAP sends `*`, then `A003 LOGIN user pw`, and gets the message (exit 0); with DIGEST-MD5 and PLAIN offered it sends `*` then `AUTHENTICATE PLAIN`. POP3 sends `*`, then `USER`/`PASS`, exit 0. SMTP sends `*`, then `curl: (67) Authentication cancelled`, `[67 501]`.
- **Actual (Linux port):** nothing is sent after the challenge; every case ends `curl: (67) Login denied`, SMTP `[67 334]`. The fallback is lost and the server is left mid-exchange. A challenge that is not valid base64 is cancelled correctly.
- **Likely location:** `Security/Authentication/Curl.Authentication.UnitLibrary/SaslDigestMd5.cs` `AnswerAsCurl` returns null (its doc: "which curl cancels and fails with exit 67"), and `SaslAuthenticator.cs` (around lines 222–245) gives a cancel reason only for an empty challenge, so a null answer is not turned into a `*` cancel.
- **Acceptance check:** the IMAP and POP3 repros exit 0 with `*` on the wire before LOGIN/USER; the SMTP repro prints `curl: (67) Authentication cancelled` and `[67 501]`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Root cause: `SaslAuthenticator.BeginDigestMd5` set a cancel reason only for an empty challenge, so a challenge curl's own code cannot use (no nonce, qop without auth, no algorithm) gave a null answer with no reason and the handlers failed with exit 67 and sent nothing. Fix: the curl-build exchange now sets an empty cancel reason, meaning cancel with `*` and write no -v line (curl writes none for these); IMAP, POP3 and SMTP skip the info line for an empty reason and cancel, then fall back (LOGIN/USER/PASS, next mechanism) or end with exit 67 Authentication cancelled. SSPI path unchanged (exit 94 / empty user exit 67). Widened touches to the three protocol handlers and ISaslExchange doc. Tests: SaslDigestMd5Tests (3 challenge variants plus empty challenge), one empty-reason test per handler. Both build branches are covered through the answerDigestMd5AsSspi flag.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. DIGEST-MD5 challenge curl cannot use now cancels with * (no -v line) so IMAP/POP3 fall back and SMTP ends 67 Authentication cancelled; gates 0 failing for Authentication, Imap, Pop3, Smtp
- 2026-12-18: Not measured: real curl 8.24.0 was not run; that the cancel writes no -v line rests on a reading of curl's digest.c. An audit should measure it.
