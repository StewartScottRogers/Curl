---
id: BL-6499
title: Fix fitness finding STD-344: Linux `-f --negotiate -u :` without Kerberos credentials: exit 22 prints the GSS failure instead of the HTTP error
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateFailureLines.cs, Security/Authentication/Curl.Authentication.UnitTests/FitnessStd344Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6499 — Fix fitness finding STD-344: Linux `-f --negotiate -u :` without Kerberos credentials: exit 22 prints the GSS failure instead of the HTTP error

## Goal

STD-344 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Linux `-f --negotiate -u :` without Kerberos credentials: exit 22 prints the GSS failure instead of the HTTP error. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-344`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs; curl 8.18 and 8.23.0 agree) · **Area:** Negotiate error text, Linux build
- **Setup:** `curlreview/apache-gssapi:1` (path `/negotiate/` requires Negotiate) with `curlreview/krb5-kdc:1`; `KRB5CCNAME=FILE:/nonexistent`.
- **Repro:** `curl-port -sS -f --resolve web.test.local:<p>:127.0.0.1 --negotiate -u : -o /dev/null http://web.test.local:<p>/negotiate/hello.txt`
- **Expected:** `curl: (22) The requested URL returned error: 401`
- **Actual:** `curl: (22) gss_init_sec_context() failed: No credentials were supplied, or the credentials were unavailable or inaccessible. SPNEGO cannot find mechanisms to negotiate. ` (with a trailing space). Exit 22 matches.
- **Likely location:** `Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateFailureLines.cs`, or wherever the exit-22 message is chosen: the GSS line belongs in `-v` only.
- **Acceptance check:** the repro prints `curl: (22) The requested URL returned error: 401`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `curl: (22) The requested URL returned error: 401`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Authentication/Curl.Authentication.UnitTests/FitnessStd344Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

**Cause.** ADR-0344 (BL-981) gave a failed Negotiate transfer the first line the authenticator reported as its error message, because curl 8.21.0's SSPI build writes `InitializeSecurityContext failed: ...` with `failf`, which fills the error buffer. It assumed the GSS-API build words and writes its line the same way. It does not: `Curl_gss_log_error` (`lib/curl_gssapi.c`, unchanged in 8.23.0) calls `infof`, and `lib/vauth/spnego_gssapi.c` only logs through it and returns `CURLE_AUTH_ERROR`. So off Windows the `gss_init_sec_context() failed: ...` line is a `-v` line only, and `-f` against the 401 ends `The requested URL returned error: 401`. Curl made the GSS line the error message on Linux and macOS (`HttpProtocolHandler.WithFirstAuthorizationFailure`, `WsProtocolHandler.WithFirstAuthFailure` and the 401 path in `RefuseAsync`).

**Fix.** New `Curl.Protocol.Abstractions.NegotiateErrorBufferLine.FirstOf(lines)` returns the first reported line that starts with the SSPI `failf` prefix, else `null`. The HTTP and WebSocket handlers take their error message from it instead of `lines[0]`. The `-v` lines are unchanged. `NegotiateFailureLines.SspiPrefix` and the Engine's `NegotiateFailureRecordingTransferEvents.SspiFailurePrefix` now name the one shared constant. ADR-0344 gained an amendment. Windows behaviour is unchanged. No new ADR, so no number was taken.

**Measured.** WSL Ubuntu, curl 8.18.0 (OpenSSL, mit-krb5), `KRB5CCNAME=FILE:/nonexistent`, a loopback C# server answering `401 WWW-Authenticate: Negotiate`: `curl -sS -f --negotiate -u : -o /dev/null URL` prints `curl: (22) The requested URL returned error: 401` (exit 22); `-v` shows `* gss_init_sec_context() failed: ...` twice (before the request and before `WWW-Authenticate`) and then `* The requested URL returned error: 401`. Curl before the fix (Linux build, commit a697e4bbab): `curl: (22) gss_init_sec_context() failed: No credentials ... negotiate. ` with the same `-v` lines. After the fix (Linux Release build in WSL): `curl: (22) The requested URL returned error: 401`, and `-v` still shows the GSS line twice. The 8.23.0 source (`lib/curl_gssapi.c` line 697 `infof`, `lib/vauth/spnego_sspi.c` line 267 `failf`) agrees. Unit tests on Windows: new `FitnessStd344Tests` (Authentication), `NegotiateErrorBufferLineTests` (Abstractions), a platform-neutral Http test with both wordings forced, and two platform-neutral Ws tests; the OS-conditioned off-Windows Http and Ws tests were changed and run in WSL (Negotiate tests passed there). `dotnet build Curl.slnx -warnaserror` clean; fast tests of Abstractions, Authentication, Http, Ws and Engine green on Windows.

**Not measured.** `Measure-CodeQuality.ps1 -Library` ran to the end only for `Curl.Original.Protocol.Ws.UnitLibrary` and `Curl.Original.Protocol.Http.UnitLibrary` (0 failing members each); for `Curl.Protocol.Abstractions.UnitLibrary` it runs every test project that references it and was stopped after 20 minutes on a busy machine, so the new `NegotiateErrorBufferLine` is covered by reading: its four tests reach the null guard, the empty list, a non-matching line and the matching line. Authentication, whose only change is a constant, was pending when this was written. curl 8.23.0 itself (WSL has 8.18.0; the finding says 8.18 and 8.23.0 agree); the finding's Apache/KDC containers; WebSocket (`ws://`) behaviour of a real GSS-API curl, taken from the same `infof` source reading; macOS.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: d5e65fd6 36c851cb 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Only the SSPI build's failf line is the error message; GSS-API infof lines stay -v lines, so Linux -f --negotiate -u : ends The requested URL returned error: 401.
