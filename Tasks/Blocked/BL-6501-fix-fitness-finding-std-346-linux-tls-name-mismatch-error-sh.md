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
completed:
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

- [ ] the repro prints `'café.test'`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd346Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl's OpenSSL build names the host as the URL spelled it in the host name mismatch message; Curl passed the `xn--` form (`CurlUrl.IdnHost`) to the TLS provider and printed that. Measured with WSL curl 8.18.0 (OpenSSL 3.5.5) against `openssl s_server` (certificate for `localhost`, `--resolve xn--caf-dma.test`): `café.test`, `CAFÉ.test` (case kept), `caf%C3%A9.test` (decoded to `café.test`), `café.test.`, `LOCAL.test` and a typed `xn--caf-dma.test` all print as typed, for both the SAN message and the CN message.

Fix: `ConnectTarget.TlsDisplayHost` (new, null by default), set by `HttpProtocolHandler` only for a name converted to its `xn--` form (not for IPv6 literals or already-ASCII hosts); `ConnectResult.WithErrorMessage`; `TcpConnector.NamingHostAsTyped` rewrites `target hostname '<ace>'` to the typed host through `TlsFailureMessages.OpenSslMismatchNamingTypedHost`. The Schannel text never contains that phrase, so Windows output is unchanged.

Verified on Windows: `dotnet build Curl.slnx -warnaserror` clean; fast tests of Curl.Protocol.Abstractions.UnitTests, Curl.Original.Protocol.Http.UnitTests and Curl.Networking.UnitTests green; `Measure-CodeQuality.ps1 -Library` for the three changed libraries lists 0 failing members.

Not verified: the end-to-end repro through a Linux build of Curl (not built in WSL), so the first and last criteria stay unticked; only HTTP(S) targets carry the typed host (other protocols' TLS mismatch messages still show the `xn--` form); the fast tests of the whole solution were not run, only the three changed projects.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: a051cc4b 9e847e6e 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Blocked. Code and unit tests done; the Linux end-to-end repro and the full-solution fast test run were not run, so two criteria stay unticked
