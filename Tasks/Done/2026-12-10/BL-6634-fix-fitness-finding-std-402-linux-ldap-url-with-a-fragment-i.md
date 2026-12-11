---
id: BL-6634
title: Fix fitness finding STD-402: Linux ldap:// URL with a #fragment ignores the fragment and succeeds; curl's OpenLDAP backend keeps it in the URL and fails
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd402Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6634 â€” Fix fitness finding STD-402: Linux ldap:// URL with a #fragment ignores the fragment and succeeds; curl's OpenLDAP backend keeps it in the URL and fails

## Goal

STD-402 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Linux ldap:// URL with a #fragment ignores the fragment and succeeds; curl's OpenLDAP backend keeps it in the URL and fails. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-402`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** LDAP · **Platforms:** Linux (the Windows build matches System32 WinLDAP curl, which also ignores the fragment)
- **Server:** `osixia/openldap:1.5.0` on `localhost:<p>`, admin `cn=admin,dc=example,dc=org` / `admin`.
- **Repro:** `curl -sS -m10 -u cn=admin,dc=example,dc=org:admin "<url>"` for:
  - `ldap://localhost:<p>/dc=example,dc=org??base#frag`: curl 8.18 and 8.23.0 `curl: (3) LDAP local: bad or missing scope`; port prints the entry, exit 0.
  - `ldap://localhost:<p>/dc=example,dc=org#frag`: curl `curl: (39) LDAP remote: search failed No such object`; port prints the entry, exit 0.
  - `ldap://localhost:<p>/dc=example,dc=org?cn?sub?(uid=alice)#x`: curl `curl: (39) LDAP local: ldap_search_ext Bad search filter`; port prints alice's `cn`, exit 0.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/` (URL parsing, `LdapProtocolHandler.cs`): in the OpenLDAP dialect keep the fragment on the last present LDAP URL part, as curl's openldap.c does when it hands the URL to `ldap_url_parse`; leave the WinLDAP dialect as it is.
- **Acceptance check:** on Linux the three URLs exit 3, 39, 39 with the messages above; on Windows they still return the entries.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] on Linux the three URLs exit 3, 39, 39 with the messages above; on Windows they still return the entries.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd402Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: OpenLdapUrlReader read only the path and query of the parsed URL, dropping the fragment; curl's openldap.c hands libldap the whole URL, so the fragment stays on the last part present. Fix: the OpenLDAP reader appends #fragment to the DN (no query) or to the query before splitting, so it spoils the scope (exit 3) or filter (exit 39) or names a missing DN (39). WinLdapUrlReader unchanged, still ignores it. Test: FitnessStd402Tests (platform-neutral, reader level, both dialects).

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: e62ef1d3 294ad500 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. OpenLDAP reader keeps the URL fragment on the last part; WinLDAP still ignores it
