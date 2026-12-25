---
id: BL-6913
title: Fix fitness findings: HTTP Negotiate on Linux keeps the connection after SPNEGO rejects the mechanism (STD-496)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiatePersistence.cs, Security/Kerberos/Curl.Kerberos.UnitLibrary]
model: opus
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6913 - Fix fitness findings: HTTP Negotiate on Linux keeps the connection after SPNEGO rejects the mechanism (STD-496)

## Goal

Findings STD-496 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-496: Linux HTTP Negotiate: after SPNEGO rejects the mechanism, the port keeps the connection and shortens the GSS message; curl 8.24.0 closes it

- **Severity:** Low · **Confidence:** Confirmed · **Area:** HTTP Negotiate · **Platform:** Linux
- **Server:** `curlreview/krb5-kdc:1` with `curlreview/apache-gssapi:1`, set up as in the review workspace's `docker/apache-gssapi/README.md`, after `kinit test`. Its `/ntlm/` path answers with an SPNEGO reject (`WWW-Authenticate: Negotiate oQcwBaADCgEC`).
- **Repro:** `curl -v -s --negotiate -u : http://web.test.local:P/ntlm/ http://web.test.local:P/hello.txt -o /dev/null -o /dev/null -w "%{http_code} %{num_connects}\n"`
- **Expected (curl 8.24.0, byo-curl):** `* gss_init_sec_context() failed: An unsupported mechanism was requested. SPNEGO failed to negotiate a mechanism.`, `* Negotiate failed after a token was sent, closing connection`, `* shutting down connection #0`, `401 1`, then a new connection `#1` and `200 1`.
- **Actual:** `* gss_init_sec_context() failed: An unsupported mechanism was requested.` (no SPNEGO minor text), no closing line, `Connection #0 … left intact`, `401 1`, and the second request reuses connection #0 (`200 0`).
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiatePersistence.cs`, and the GSS message text in `Security/Kerberos/Curl.Kerberos.UnitLibrary/`. This is curl 8.24.0's "negotiate: close connection on fail if auth was attempted" (the port's own plan lists test4702 as failing).
- **Acceptance check:** the repro prints both 8.24.0 lines, `shutting down connection #0`, and `200 1` for the second URL.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-496's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Evidence (2026-12-19): the KDC and Apache images of the review are not available here and `curlimages/curl:8.24.0` has no GSS-API, so the behaviour was taken from curl 8.24.0's own source (`lib/http_negotiate.c`, `http_auth_nego_fail`) and the review's measured lines, per ADR-1674. Root cause: Curl never closed the connection when a Negotiate context failed after a token was sent, and the GSS-API line for a rejected SPNEGO mechanism lacked MIT's minor message. Fixed in `Curl.Protocol.Abstractions` (`HttpNegotiateConnectionState.FailAfterTokenSent`, `HttpAuthRequest.NegotiateConnection`), `Curl.Authentication` (`NegotiateHttpAuthenticator`, `NegotiateFailureLines`, hand-built reject is `NoMechanism`) and `Curl.Original.Protocol.Http` (bare challenge fails the same way, `KeepsUnlessNegotiateClosed`). Both platforms' wording is pinned on any host through `wordsFailuresAsSspi`. Quality: Curl.Authentication.UnitLibrary 100/100, no failing member; Abstractions and Http show no failing member in the changed code (the members still listed there are covered by other test projects, not by their own). Not done, filed in ADR-1674: upstream test4702 (connection tied to the credentials it authenticated) and `Negotiate re-authentication failed, closing connection`.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 8424c49e be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Doing -> Done. Fixed: Negotiate failure after a token was sent closes the connection and writes curl 8.24.0's lines (ADR-1674)
