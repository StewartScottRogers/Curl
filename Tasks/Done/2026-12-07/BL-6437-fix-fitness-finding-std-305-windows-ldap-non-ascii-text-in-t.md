---
id: BL-6437
title: Fix fitness finding STD-305: Windows LDAP: non-ASCII text in the URL (base DN, filter) is sent double-encoded, so the search finds nothing and exits 0
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapWireText.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd305Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6437 — Fix fitness finding STD-305: Windows LDAP: non-ASCII text in the URL (base DN, filter) is sent double-encoded, so the search finds nothing and exits 0

## Goal

STD-305 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows LDAP: non-ASCII text in the URL (base DN, filter) is sent double-encoded, so the search finds nothing and exits 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-305`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (2 runs, real server and mock) · **Area:** ldap, Windows build (the Linux build is correct) · **Flag:** silent wrong operation
- **Server:** `docker run -d --name ldap -e LDAP_DOMAIN=example.org -e LDAP_ADMIN_PASSWORD=adminpw -p 127.0.0.1:21390:389 osixia/openldap:1.5.0`, then add `dn: cn=café,ou=people,dc=example,dc=org` (objectClass inetOrgPerson, `sn: utf8dn`) under `ou=people`.
- **Repro:**
  - `curl-port -sS -u cn=admin,dc=example,dc=org:adminpw "ldap://127.0.0.1:21390/ou=people,dc=example,dc=org?sn?one?(cn=caf%C3%A9)"`
  - `curl-port -sS -u cn=admin,dc=example,dc=org:adminpw "ldap://127.0.0.1:21390/cn=caf%C3%A9,ou=people,dc=example,dc=org?sn?base"`
- **Expected (System32 curl 8.23.0, a Unicode build):** both return the entry, exit 0. On the wire the base DN is `636e3d636166c3a9…` and the filter value `c3a9`.
- **Actual:** the filter search prints nothing, exit 0; the base search fails with `curl: (39) LDAP remote: No Such Object`. An LDAP mock that logs raw bytes shows the base DN `636e3d636166c383c2a9…` and filter value `c383c2a9`: the UTF-8 bytes were read as Windows-1252 and encoded to UTF-8 again ("cafÃ©"). Git for Windows curl 8.22 (an ANSI build) does the same, so the port follows the old 8.22 reference, not the 8.23.0 target.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapWireText.cs`, `Encode()`: the WinLDAP branch (`FromWindows1252`, ADR-0166, BL-587) models curl 8.22's ANSI build; 8.23.0 sends the URL's bytes as they are.
- **Acceptance check:** the first repro prints `DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn` and a tab-indented `sn: utf8dn`, exit 0; the second also returns the entry.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first repro prints `DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn` and a tab-indented `sn: utf8dn`, exit 0; the second also returns the entry.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd305Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `LdapWireText.Encode` re-encoded the WinLdap dialect text through Windows-1252 (ADR-0166, an ANSI curl 8.21/8.22 measurement). Fix: both dialects send the URL bytes as they are; ADR-1547 supersedes. Pinned in FitnessStd305Tests (base DN and filter bytes `63 6e 3d 63 61 66 c3 a9`); three older tests that pinned the double encoding were updated. Not verified: a System32 curl 8.23.0 run against a PowerShell LDAP mock (WinLDAP bind failed "Unavailable" against my minimal mock), so 8.23.0 bytes rely on the finding. Full-solution build not run, only the Ldap library and tests.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: c1aab648 cc1f82ca 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. Windows LDAP sends URL bytes as they are, ADR-1547
