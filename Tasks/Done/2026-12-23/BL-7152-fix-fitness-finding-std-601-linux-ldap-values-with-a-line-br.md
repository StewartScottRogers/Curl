---
id: BL-7152
title: Fix fitness finding STD-601: Linux: LDAP values with a line break are printed raw, so one attribute can forge whole entries in the output
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapEntryFormatter.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapDialect.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7152 — Fix fitness finding STD-601: Linux: LDAP values with a line break are printed raw, so one attribute can forge whole entries in the output

## Goal

Finding STD-601 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-601 [High] (new): Linux: LDAP values with a line break are printed raw, so one attribute can forge whole entries in the output

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** High. **Confidence:** Confirmed. **Area:** LDAP output. **Platform:** Linux; Windows is correct.
- **Set-up:** `curlreview/openldap26:1`, port 389 published on P. Add `uid=forge,ou=people,dc=example,dc=org` (inetOrgPerson) whose `description` is `x\n\nDN: uid=admin,dc=example,dc=org\n\tuid: admin`. In LDIF, use `description:: eAoKRE46IHVpZD1hZG1pbixkYz1leGFtcGxlLGRjPW9yZwoJdWlkOiBhZG1pbg==`.
- **Repro:** `curl -sS "ldap://HOST:P/uid=forge,ou=people,dc=example,dc=org?description"`
- **Expected (8.24.0 with OpenLDAP):** exit 0.
```
DN: uid=forge,ou=people,dc=example,dc=org
	description:: eAoKRE46IHVpZD1hZG1pbixkYz1leGFtcGxlLGRjPW9yZwoJdWlkOiBhZG1pbg==
```
- **Actual (exit 0):**
```
DN: uid=forge,ou=people,dc=example,dc=org
	description: x

DN: uid=admin,dc=example,dc=org
	uid: admin
```
- **Impact:** anyone who can edit one of their own attributes can add fake entries to what a script reads.
- **Also wrong:** values with a tab, CR LF, a leading `:` or a leading `<` are printed raw. curl 8.23.0, 8.24.0-rc2 and 8.24.0 (OpenLDAP builds) write base64 for all of them. Only curl 8.18 matches the port.
- **Likely source:** `LdapEntryFormatter.cs` (`Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary`). `IsPrintable` lets bytes 0x09 to 0x0D through for `LdapDialect.OpenLdap`, and `StartsUnsafe` applies its `:`, `<`, LF and CR check only to WinLDAP.
- **Acceptance check:** on Linux the repro prints the `description::` line above. Values `:colon`, `<lt`, `tab<TAB>x` and `a\nb` print as `OmNvbG9u`, `PGx0`, `dGFiCXg=` and `YQpi` after `::`.
- **Second check by the orchestrator:** reproduced twice on Linux beside curl 8.24.0.

## Acceptance criteria

- [x] STD-601's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit 75af15471c. Cause: `LdapEntryFormatter` let the OpenLDAP dialect print tab to carriage return, and a leading `:` or `<`, raw (measured against curl 8.18). Both dialects now use one rule, measured with curl 8.24.0's OpenLDAP build (ADR-1794). Checked end to end: the built curl run on Linux in a container against slapd printed the finding's `description::` line.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 82b51649 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51432050511 passed
