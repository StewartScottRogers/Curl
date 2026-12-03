---
id: BL-6219
title: Fix fitness finding STD-259: Linux --negotiate: the Kerberos AP-REQ does not request mutual authentication
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Kerberos.UnitLibrary/KerberosGssContext.cs, Curl.Kerberos.UnitLibrary/KerberosApRequest.cs, Curl.Kerberos.UnitTests/KerberosGssContextMutualAuthenticationTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6219 — Fix fitness finding STD-259: Linux --negotiate: the Kerberos AP-REQ does not request mutual authentication

## Goal

STD-259 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Linux --negotiate: the Kerberos AP-REQ does not request mutual authentication. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (curl requests mutual auth; the port's request lets the server skip proving itself, and the response headers differ) · **Confidence:** Confirmed · **Area:** HTTP Negotiate, Linux build.
- **Servers:** `curlreview/krb5-kdc:1` (network alias `kdc`) and `curlreview/apache-gssapi:1` (alias `web.test.local`, published on `127.0.0.1:43180`). In a `debian:bookworm-slim` container on the same network: `kinit test` (password `test`), `kvno HTTP/web.test.local`; copy the ccache to the host and set `KRB5CCNAME` to it.
- **Repro:** `curl -s --resolve web.test.local:43180:127.0.0.1 -o /dev/null -w "%{http_code} hs=%{size_header}\n" --negotiate -u : http://web.test.local:43180/negotiate/hello.txt`; decode the `Authorization: Negotiate` token from `-v` and read the AP-REQ `ap-options`.
- **Expected (REF2 8.18):** `200 hs=506`; `ap-options` `0x20000000` (mutual-required); the server returns an AP-REP (`WWW-Authenticate: Negotiate oYG3…`).
- **Actual (.NET Linux):** `200 hs=290`; `ap-options` 0; the server answers only `WWW-Authenticate: Negotiate oRQwEqADCgEAoQsGCSqGSIb3EgECAg==`. `/both/` and `--anyauth` give `hs=507` vs curl's 723.
- **Likely location:** `Curl.Kerberos.UnitLibrary`, AP-REQ / GSS checksum flags: set mutual-required and `GSS_C_MUTUAL_FLAG`, as `Curl_gss_init_sec_context` does with `mutual_auth=TRUE`.
- **Acceptance check:** the repro prints `200 hs=506`, and the AP-REQ `ap-options` is `0x20000000`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the repro prints `200 hs=506`, and the AP-REQ `ap-options` is `0x20000000`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Kerberos.UnitTests/KerberosGssContextMutualAuthenticationTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 02229418 7f3a0652 06ae493a efc6e1b7.
