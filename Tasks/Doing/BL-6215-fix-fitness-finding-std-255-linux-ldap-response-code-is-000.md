---
id: BL-6215
title: Fix fitness finding STD-255: Linux LDAP: %{response_code} is 000 on LDAP errors; curl reports the LDAP result code
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs, Curl.Original.Protocol.Ldap.UnitTests/LdapResponseCodeOnErrorTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6215 — Fix fitness finding STD-255: Linux LDAP: %{response_code} is 000 on LDAP errors; curl reports the LDAP result code

## Goal

STD-255 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Linux LDAP: %{response_code} is 000 on LDAP errors; curl reports the LDAP result code. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** LDAP write-out, Linux build (Windows matches REF1, which also prints 000).
- **Servers:** `osixia/openldap:1.5.0 -e LDAP_DOMAIN=example.org -e LDAP_ADMIN_PASSWORD=adminpw` on `127.0.0.1:42390`; OpenDJ on `127.0.0.1:42389` (base `dc=example,dc=com`, with a referral entry `ou=elsewhere`).
- **Repro:**
  - `curl -sS -u cn=admin,dc=example,dc=org:adminpw -w "%{response_code}\n" "ldap://127.0.0.1:42390/dc=nonexist??sub"`
  - the same with a wrong password
  - `curl -sS -w "%{response_code}\n" "ldap://127.0.0.1:42389/ou=elsewhere,dc=example,dc=com??base"`
- **Expected (REF2 8.18):** `032` (exit 39), `049` (exit 67), `010` (exit 39).
- **Actual (.NET Linux):** `000` in all three; exit codes and stderr match.
- **Likely location:** `Curl.Original.Protocol.Ldap.UnitLibrary`, the OpenLDAP dialect's result handling: store the LDAP result code as the response code.
- **Acceptance check:** the first repro prints `032` and exits 39.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the first repro prints `032` and exits 39.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Ldap.UnitTests/LdapResponseCodeOnErrorTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 2b4d3d4d 1a4f0d0e 06ae493a efc6e1b7.
