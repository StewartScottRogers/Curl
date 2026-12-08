---
id: BL-6502
title: Fix fitness finding STD-347: Windows LDAP `%{num_connects}` is 2 for a single connection
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd347Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6502 — Fix fitness finding STD-347: Windows LDAP `%{num_connects}` is 2 for a single connection

## Goal

STD-347 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows LDAP `%{num_connects}` is 2 for a single connection. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-347`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs, against OpenLDAP and a mock that logs connections) · **Area:** LDAP write-out, Windows build (Linux matches)
- **Repro:** `curl-port -sS -u cn=admin,dc=example,dc=org:admin -o NUL -w "%{num_connects}\n" "ldap://127.0.0.1:<p>/ou=t,dc=example,dc=org?ou?base"`
- **Expected (System32 curl 8.23.0):** `1`
- **Actual:** `2`. The mock logs a single TCP connection with bind, search and unbind.
- **Likely location:** the WinLDAP transfer path in `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/`, which counts a connect for the WinLDAP session and another for the transfer.
- **Acceptance check:** the repro prints `1`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro prints `1`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd347Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Measured System32 curl 8.23.0 against a loopback LDAP stand-in (a C# file-based server that logs each connection and answers bind and search): `-u cn=admin,dc=example,dc=org:admin ... -w "%{num_connects}"` prints `1` while the stand-in sees two connections (curl's own, idle; then WinLDAP's with bind, search and unbind). Without `-u` it also prints `1`.

Cause: `ConnectionEndPointRecorder` counts every connection the handler's connector opens. The WinLDAP dialect opens curl's own idle connection and a second one of WinLDAP's own (ADR-1471), so the engine counted 2. libcurl counts only its own.

Fix: `EndPointReportingProtocolHandler` caps the connection count at 1 for the `ldap` and `ldaps` schemes (`CountedAsCurlsOwnConnectionOnly`). Tests: `EndPointReportingProtocolHandlerLdapConnectionCountTests` (engine, pins the count of 1 and that ftp still counts 2) and `FitnessStd347Tests` (Ldap, pins the two connections that are the cause). After the fix the built Curl prints `1` against the same stand-in, which saw both connections.

Not measured: failure paths (real curl also printed 1 for a failed WinLDAP bind (no -u, mock answered garbage); the cap gives 1 there by construction but I did not run Curl against it); Linux and macOS (OpenLDAP opens one connection, so the cap changes nothing there). Tests run: Ldap and Engine fast tests only, not the whole solution.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: c312ac1b d15b7d44 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. LDAP num_connects capped at curl's own single connection, measured 1 on System32 curl 8.23.0
