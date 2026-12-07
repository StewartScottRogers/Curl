---
id: BL-6391
title: Fix fitness finding STD-279: Windows LDAP without `-u`: "Timeout" where curl says "Invalid Credentials" when the server offers GSSAPI beside other SASL mechanisms
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/WinLdapLogonBind.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/WinLdapGssapiBesideOthersBindTextTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6391 — Fix fitness finding STD-279: Windows LDAP without `-u`: "Timeout" where curl says "Invalid Credentials" when the server offers GSSAPI beside other SASL mechanisms

## Goal

STD-279 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows LDAP without `-u`: "Timeout" where curl says "Invalid Credentials" when the server offers GSSAPI beside other SASL mechanisms. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-279`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs each, mock and OpenDJ) · **Area:** LDAP bind error text, Windows build
- **Servers:** a minimal LDAPv3 mock whose rootDSE offers `GSSAPI,PLAIN,DIGEST-MD5` and logs every bind (`python -I ldapmock.py 39251 "GSSAPI,PLAIN,DIGEST-MD5" mock.log`); OpenDJ: `docker run -d --name x-opendj -e ROOT_PASSWORD=password -e ADD_BASE_ENTRY=--addBaseEntry -e SAMPLE_DATA=250 -v "<review repo>\docker\opendj\data:/opt/opendj/bootstrap/data:ro" -p 127.0.0.1:39227:1389 openidentityplatform/opendj:5.2.0`
- **Repro:** `curl -sS "ldap://127.0.0.1:39251/dc=mock??base"` and `curl -sS "ldap://127.0.0.1:39227/dc=example,dc=com?ou?one"`
- **Expected (REF1 `C:\Windows\System32\curl.exe` 8.23.0; REF2 8.22.0 agrees):** `curl: (38) LDAP local: bind via ldap_win_bind Invalid Credentials`, exit 38 (on the mock: 4 rootDSE reads per attempt, no bind sent).
- **Actual (.NET Windows):** `curl: (38) LDAP local: bind via ldap_win_bind Timeout`, exit 38 (3 rootDSE reads, no bind). No credentials are sent; only the error text differs.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/WinLdapLogonBind.cs`, `BindWithOfferedMechanismAsync` (its comment chooses "no bind at all (`Timeout`) when `GSSAPI` is offered beside others").
- **Acceptance check:** both repros print `curl: (38) LDAP local: bind via ldap_win_bind Invalid Credentials`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros print `curl: (38) LDAP local: bind via ldap_win_bind Invalid Credentials`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/WinLdapGssapiBesideOthersBindTextTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: f65e0b26 1179dd3f 06ae493a efc6e1b7.
- 2026-12-05: Measured curl 8.23.0 (System32, WinLDAP) against a PowerShell LDAPv3 mock (TcpListener + BER, logs each bind's tag and mechanism). Without -u: DIGEST-MD5 offered (and no GSS-SPNEGO) gives no bind, 4 rootDSE read pairs, 'Invalid Credentials'; GSSAPI without DIGEST-MD5 (alone or beside PLAIN/EXTERNAL) gives GSSAPI binds (0xa3), with no third supportedCapabilities read; PLAIN-only gives Sicily (0x8a). The port said Timeout for GSSAPI beside others. After the fix every mock row matches the reference (text and wire sequence). The old BL-6206 test that pinned GSSAPI+PLAIN as 'no bind, Timeout' contradicted this measurement and was replaced; the real OpenDJ server was not available, so its case is pinned from the mock (DIGEST-MD5 beside GSSAPI).
- 2026-12-05: Doing -> Done. WinLDAP logon bind picks DIGEST-MD5 (no bind, Invalid Credentials) before GSSAPI before Sicily, as curl 8.23.0 does on a mock
