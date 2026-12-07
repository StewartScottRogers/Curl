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
completed:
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

- [ ] the repro prints `curl: (22) The requested URL returned error: 401`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Authentication/Curl.Authentication.UnitTests/FitnessStd344Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: d5e65fd6 36c851cb 06ae493a efc6e1b7.
