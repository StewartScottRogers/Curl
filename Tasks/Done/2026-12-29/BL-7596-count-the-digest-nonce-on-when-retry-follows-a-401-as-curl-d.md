---
id: BL-7596
title: Count the Digest nonce on when --retry follows a 401 as curl does
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary]
requirement: none
created: 2026-12-29
completed: 2026-12-29
---
# BL-7596 — Count the Digest nonce on when --retry follows a 401 as curl does

## Goal

A `--retry` that follows a transfer ending with the server's 401 sends the nonce count that curl 8.24.0 sends.

## Context

Found by lane 1 in BL-7591, measured on Windows: Curl answers with `nc=00000001` where curl sends `nc=00000002`, with or without a refused connect in between. The proxy's count already matches. A server that checks the count can take a repeated one for a replay.

## Acceptance criteria

- [x] curl 8.24.0 is measured for `--digest` and `--anyauth` with `--retry` after a 401, with the same nonce and with a new one in the challenge, and Curl sends the same `Authorization` headers apart from random values.
- [x] The BL-7518 and BL-7591 cases still match.
- [x] Unit tests pin the count.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Session lane 1, 2026-12-29. Curl differed on Windows only, for the server's login; fixed. ADR-2024 amended.

- curl 8.24.0 has two behaviours after a 401 without `stale=true` refuses a Digest answer. The Windows (Schannel, SSPI) build keeps the answer's nonce: `--retry` counts 1, 2, 3, 4 on it, whatever nonce later 401s name; libcurl's next perform does the same (measured with the official `libcurl-x64.dll`). The Linux (OpenSSL) build takes the 401's nonce and counts from 1. `stale=true` changes the nonce on both.
- Curl behaved as the Linux build everywhere. It now keeps the answer on Windows (`IHttpAuthenticator.KeepsNonceOfRefusedDigestAnswer`, `TransferReport.KeepsSentDigestAnswer`); off Windows nothing changed.
- A kept answer without `qop` is now hashed again for the request it goes on, on every platform (`DigestAuthenticator.RepeatAuthorization`); it was resent with the earlier URL's `uri`.
- Windows: `--digest` and `--anyauth`, server and proxy, same nonce, new nonce, `stale=true` and four 401s: all sixteen send curl's nonce and count. Linux: next URL and `--retry`, with and without `qop` and `stale=true`: all six send curl's.
- The BL-7518 and BL-7591 sequences were measured again on Windows and send curl's requests.
- Upstream cases 2024 and 2027 are for builds without SSPI and still pass. `CurlEasyKeptDigestTests` now pins nonce 4 on Windows and 5 elsewhere.
- Outside `touches`: Protocol.Abstractions, Authentication, `Curl.Authentication.UnitTests` and `Libcurl.UnitTests`.
- Not looked at: after a refused proxy answer Curl keeps the nonce on every platform; the Linux build's proxy login was not measured.

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1b186b3a adde70b2 67039723 c271975f efc6e1b7.
- 2026-12-29: Doing -> Done. CI run 52584910887 passed
