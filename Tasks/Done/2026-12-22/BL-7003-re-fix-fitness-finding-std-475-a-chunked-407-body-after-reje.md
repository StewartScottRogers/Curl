---
id: BL-7003
title: Re-fix fitness finding STD-475: A chunked 407 body after rejected proxy credentials is still read to the end
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7003 — Re-fix fitness finding STD-475: A chunked 407 body after rejected proxy credentials is still read to the end

## Goal

Finding STD-475 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The finding, verbatim:

### STD-475 (PARTLY FIXED): A chunked 407 body after rejected proxy credentials is still read to the end

- **Severity:** Medium. **Confidence:** Confirmed. **Area:** CONNECT. **Platform:** both. Remainder of STD-475.
- **Set-up:** proxy on P answers CONNECT with `407`, `Proxy-Authenticate: Basic realm="p"`, `Transfer-Encoding: chunked`, then sends `5\r\nhello\r\n` every 0.3 s forever.
- **Repro:** `curl -sS -p -x http://127.0.0.1:P -U a:b -m 5 -w "[%{http_connect} %{exitcode}]" http://s.example/`
- **Expected:** at once `curl: (7) CONNECT tunnel failed, response 407`, `[407 7]`.
- **Actual:** after 5 s `curl: (28) Connection timed out after N milliseconds`, `[407 28]`. A truncated chunked body or a bad chunk size gives exit 56 instead of 7.
- **Source:** `Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs`, `GiveUpOnUnanswered407Async` (skips the body only when `!reply.IsChunked`).
- **Acceptance:** endless, truncated and malformed chunked bodies all give exit 7 at once.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-475's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22: Measured against curl 8.24.0 on Linux by BL-6997's lane, nothing changed yet. (1) curl skips the 407 body and exits 7 at once only when the 407 offers the scheme just sent (its "authentication problem"), for chunked and `Content-Length` bodies alike, with no "Ignore ..." `-v` lines; `ConnectTunnelVerboseLines.DrawsAuthenticationProblem` already decides this for Basic and Digest. (2) Otherwise the body is still read: BL-6883 (STD-475) skips any `Content-Length` body once credentials were sent, so with `-U` and a 407 offering only Digest, another scheme or none, curl times out (exit 28) where Curl exits 7. (3) NTLM is unmeasured: neither Linux curl build tried supports it.
- 2026-12-22: Measured by BL-7098's lane with `Record-CurlExchange.ps1 -HoldOpenMilliseconds`, not claimed, no code changed. The
  official Windows curl 8.24.0 agrees with (1) and (2) above: exit 7 at once for Basic, Digest and `--proxy-anyauth` refused by a
  407 offering the scheme sent (chunked or `Content-Length`; malformed chunks tried with Basic); body read (exit 28, or 56 for malformed chunks)
  when it offers another scheme, none, or no credential was sent. That build has no NTLM. For (3), Git for Windows curl 8.22.0
  (Schannel) reads the body of a 407 that answers a first Type 1 without a Type 2 (exit 28). A refused Type 3 was not measured
  (Windows' antivirus blocked the script that built a Type 2); only read in curl 8.22.0's source: `Curl_input_ntlm`
  fails with "NTLM handshake rejected" and `auth_ntlm` sets `authproblem`, so its body should be skipped. Next step: make
  `GiveUpOnUnanswered407Async` skip the body only when `DrawsAuthenticationProblem` says so, or a bare NTLM challenge refuses
  a Type 3, and read it otherwise.
- 2026-12-22: Fixed in `063daca296` (ADR-1718). Cause: a `Content-Length` body was skipped for any sent credential and a chunked one never.
  `GiveUpOnUnanswered407Async` now skips the body, whatever its framing, exactly when `DrawsAuthenticationProblem` says so, and reads it otherwise.
  Measured with Git for Windows curl 8.22.0: with `--proxy-ntlm`, a bare `NTLM` to the second Type 1 ("NTLM handshake failure (internal error)") also
  exits 7 at once without reading an endless chunked body, and under `-f` prints exit 22 `HTTP response code said error`, so the rule covers a bare
  `NTLM` to any sent NTLM value. A refused Type 3 is still **not measured** (only read in curl's source; the antivirus blocked the script).
  Tests: `FitnessStd475Tests.cs` and rows in `TcpConnectorProxyAuthProblemTests.cs`. BL-7108 is filed for `--proxy-anyauth` sending a second Type 1.
- 2026-12-22: CI run 51196836854 (93d56d56b8): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not finished yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 98f2a96e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51196836854 (93d56d56b8) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
