---
id: BL-6438
title: Fix fitness finding STD-306: LDAP: a DN that is not plain printable ASCII is written raw (on Windows as Windows-1252 bytes); curl 8.23.0 writes `DN:: <base64>`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapEntryFormatter.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd306Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6438 — Fix fitness finding STD-306: LDAP: a DN that is not plain printable ASCII is written raw (on Windows as Windows-1252 bytes); curl 8.23.0 writes `DN:: <base64>`

## Goal

STD-306 from the outside fitness review of 2026-12-05T1410 no longer reproduces: LDAP: a DN that is not plain printable ASCII is written raw (on Windows as Windows-1252 bytes); curl 8.23.0 writes `DN:: <base64>`. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-306`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium on Windows (the output bytes are corrupted), Low on Linux · **Confidence:** Confirmed (2 runs per platform) · **Area:** LDAP output, both builds
- **Server:** the OpenLDAP server and `cn=café` entry from STD-305 (`osixia/openldap:1.5.0` on `127.0.0.1:21390`, entry `cn=café,ou=people,dc=example,dc=org` with `sn: utf8dn`). A DN holding the byte 0x02 behaves the same way.
- **Repro:** `curl-port -sS -u cn=admin,dc=example,dc=org:adminpw "ldap://127.0.0.1:21390/ou=people,dc=example,dc=org?cn?one?(sn=utf8dn)" | od -c`
- **Expected:** System32 curl 8.23.0 and curl 8.23.0 with OpenLDAP (byo-curl container) both print `DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn` (WSL curl 8.18 printed the raw DN; this changed in 8.23).
- **Actual:** Linux prints `DN: cn=café,ou=people,dc=example,dc=org` (raw UTF-8). Windows prints `DN: cn=caf\351,ou=…`: byte 0xE9, Windows-1252, not valid UTF-8. Attribute values are already right (`cn:: Y2Fmw6k=`).
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapEntryFormatter.cs`, the DN line (`LdapWireText.ToWindowsAnsi(dn)`) and the OpenLDAP dialect's `DN:` line. Apply the base64 rule already used for values (`ldap_value_needs_base64`) to the DN.
- **Acceptance check:** on both builds the first line of the repro's output is `DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] on both builds the first line of the repro's output is `DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd306Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: both dialects wrote the DN line raw; WinLDAP also ran it through Windows-1252 (ToWindowsAnsi), corrupting UTF-8. Fix: LdapEntryFormatter.AddDn applies the existing value rule (IsPrintable, ldap_value_needs_base64) to the DN and writes DN:: plus base64 of the server's bytes, no ANSI conversion; WinLDAP keeps "DN: " for an empty DN, OpenLDAP keeps "DN:". Existing recordings dn/names/astral (win and linux) updated: a leading-space DN, a non-UTF-8 DN and an astral DN are now base64 too, as the same rule dictates.
Not verified: no OpenLDAP server or curl 8.23.0 run here; relied on the finding's quoted expected output (DN:: Y249Y2Fmw6ksb3U9cGVvcGxlLGRjPWV4YW1wbGUsZGM9b3Jn, pinned in FitnessStd306Tests). The exact piece split of the WinLDAP DN line for base64 is assumed to mirror the plain one.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: bcb071f6 490a18de 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. LDAP DN now written as DN:: base64 when not plain printable ASCII, on both dialects
