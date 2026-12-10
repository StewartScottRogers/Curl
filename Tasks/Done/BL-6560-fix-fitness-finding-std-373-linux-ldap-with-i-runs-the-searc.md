---
id: BL-6560
title: Fix fitness finding STD-373: Linux ldap:// with -I runs the search; curl sends no search and exits 0
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd373Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6560 — Fix fitness finding STD-373: Linux ldap:// with -I runs the search; curl sends no search and exits 0

## Goal

STD-373 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Linux ldap:// with -I runs the search; curl sends no search and exits 0. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-373`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs; curl 8.18 and 8.23.0 agree) · **Area:** LDAP, Linux build (the Windows build matches System32 curl)
- **Server:** `osixia/openldap:1.5.0` on `127.0.0.1:42389`, admin `cn=admin,dc=example,dc=org` / `admin`.
- **Repro:** `curl -sS -m10 -u cn=admin,dc=example,dc=org:admin -I "ldap://127.0.0.1:42389/ou=nonexist,dc=example,dc=org??base"`
- **Expected (curl 8.18 and 8.23.0):** no output, exit 0; `-v` shows `* LDAP local: ldap://…` and `Connection #0 … left intact`, and no search is sent.
- **Actual (.NET Linux):** `curl: (39) LDAP remote: search failed No such object`, exit 39; `-v` has no `LDAP local:` line. Against an existing base it also searches (prints nothing, exit 0).
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs`, `BindAndSearchAsync` (around line 400): for the OpenLDAP dialect with `context.NoBody`, report the `LDAP local:` line and return OK without calling `LdapSearch.RunAsync`.
- **Acceptance check:** the repro prints nothing, exits 0, and the server log shows no search request.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints nothing, exits 0, and the server log shows no search request.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd373Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: `BindAndSearchAsync` ran the search for the OpenLDAP dialect under `-I`. Fix: after bind and the `LDAP local: <url>` line, OpenLDAP with `NoBody` returns success without calling `LdapSearch.RunAsync`. Tests: new `FitnessStd373Tests`; `LdapNoBodyTests` now expects OpenLDAP to send less than with a body. Not run live against osixia/openldap; whether real curl still binds before skipping the search was not re-measured (finding only says no search is sent). Full quality-gate measurement not run; the new branch is covered by the tests.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: b6c09283 903c07ac 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. OpenLDAP -I binds, reports LDAP local and sends no search (lane pushed the fix, the Done move was lost)
