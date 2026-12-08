---
id: BL-6501
title: Fix fitness finding STD-346: Linux TLS name-mismatch error shows the punycode host where curl shows the Unicode name
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd346Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6501 — Fix fitness finding STD-346: Linux TLS name-mismatch error shows the punycode host where curl shows the Unicode name

## Goal

STD-346 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Linux TLS name-mismatch error shows the punycode host where curl shows the Unicode name. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-346`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; curl 8.23.0 checked) · **Area:** TLS error text, Linux build (Windows matches System32 curl, which shows punycode)
- **Repro:** `curl-port -sS --cacert ca.pem --resolve xn--caf-dma.test:<p>:127.0.0.1 https://café.test:<p>/` against a server whose certificate is for `localhost`.
- **Expected (curl 8.18 and 8.23.0):** `curl: (60) SSL: no alternative certificate subject name matches target hostname 'café.test'`
- **Actual:** `… target hostname 'xn--caf-dma.test'`, exit 60.
- **Likely location:** the OpenSSL-dialect host-mismatch message builder in `Transfer/Networking/Curl.Networking.UnitLibrary/`: use the display host, not the ACE host.
- **Acceptance check:** the repro prints `'café.test'`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `'café.test'`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd346Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl's OpenSSL build names the host as the URL spelled it in the host name mismatch message; Curl passed the `xn--` form (`CurlUrl.IdnHost`) to the TLS provider and printed that. Measured with WSL curl 8.18.0 (OpenSSL 3.5.5) against `openssl s_server` (certificate for `localhost`, `--resolve xn--caf-dma.test`): `café.test`, `CAFÉ.test` (case kept), `caf%C3%A9.test` (decoded to `café.test`), `café.test.`, `LOCAL.test` and a typed `xn--caf-dma.test` all print as typed, for both the SAN message and the CN message.

Fix: `ConnectTarget.TlsDisplayHost` (new, null by default), set by `HttpProtocolHandler` only for a name converted to its `xn--` form (not for IPv6 literals or already-ASCII hosts); `ConnectResult.WithErrorMessage`; `TcpConnector.NamingHostAsTyped` rewrites `target hostname '<ace>'` to the typed host through `TlsFailureMessages.OpenSslMismatchNamingTypedHost`. The Schannel text never contains that phrase, so Windows output is unchanged.

Verified on Windows: `dotnet build Curl.slnx -warnaserror` clean; fast tests of Curl.Protocol.Abstractions.UnitTests, Curl.Original.Protocol.Http.UnitTests and Curl.Networking.UnitTests green; `Measure-CodeQuality.ps1 -Library` for the three changed libraries lists 0 failing members.

End-to-end on Linux (2026-12-07, WSL Ubuntu, Release build of Curl.Console from origin/work/dark-factory 397c303e64, against `openssl s_server -www` with a `localhost` certificate, once with a SAN and once CN-only, `--resolve <ace-host>:8443:127.0.0.1`): all 12 cases give a line identical to WSL curl 8.18.0 (OpenSSL 3.5.5), exit 60. SAN message `SSL: no alternative certificate subject name matches target hostname '<host>'`, CN message `SSL: certificate subject name 'localhost' does not match target hostname '<host>'`, with `<host>` = `café.test`, `CAFÉ.test`, `café.test` (typed `caf%C3%A9.test`), `café.test.`, `LOCAL.test`, `xn--caf-dma.test`. No case differs.

Full solution fast tests on Windows (`dotnet test Curl.slnx --filter "TestCategory!=Integration"`, 2026-12-07, 397c303e64 plus this note): 115 test projects, Passed 61802, Failed 0, Skipped 370, Total 62172; build clean. Only HTTP(S) targets carry the typed host (other protocols still show the xn-- form).

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: a051cc4b 9e847e6e 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Blocked. Code and unit tests done; the Linux end-to-end repro and the full-solution fast test run were not run, so two criteria stay unticked
- 2026-12-07: Blocked -> Doing. Criteria at claim: a051cc4b 9e847e6e 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Linux build of Curl matches curl 8.18.0 on all 12 name-mismatch cases; full fast tests green (61802 passed, 0 failed)
