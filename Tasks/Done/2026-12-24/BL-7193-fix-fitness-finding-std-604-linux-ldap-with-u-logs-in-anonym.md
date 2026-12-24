---
id: BL-7193
title: Fix fitness finding STD-604: Linux: LDAP with `-u :` logs in anonymously where curl refuses
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/OpenLdapUrlReader.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferContextFactory.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary]
requirement: none
created: 2026-12-23
completed: 2026-12-24
---
# BL-7193 — Fix fitness finding STD-604: Linux: LDAP with `-u :` logs in anonymously where curl refuses

## Goal

Finding STD-604 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-604 [Low] (new): Linux: LDAP with `-u :` logs in anonymously where curl refuses

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Area:** LDAP. **Platform:** Linux.
- **Set-up:** `curlreview/openldap26:1`, port 389 published on P.
- **Repro:** `curl -sS -u ":" "ldap://HOST:P/uid=alice,ou=people,dc=example,dc=org?uid"`; also `-u ":p"` and `-u "::"`.
- **Expected (8.23.0, 8.24.0-rc2 and 8.24.0 for `-u ":"`; 8.24.0 for the other two):** `curl: (3) LDAP local: bad URL`, exit 3.
- **Actual:** `-u ":"` prints the entry, exit 0. `:p` and `::` give exit 67, `Login denied`. This is what curl 8.18 does.
- **Likely source:** `OpenLdapUrlReader.cs` or `LdapBind.cs` (not traced). This may be an upstream defect worth recording rather than copying.
- **Acceptance check:** exit 3 with the text above, or an entry in `Known-Upstream-Curl-Defects.md`.

## Acceptance criteria

- [x] STD-604's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Fixed on 2026-12-24 (lane 5), matching curl (class 2 of ADR-1611: not plainly a defect). Measured with `i81b4u/byo-curl:8.24.0`
(`curlimages/curl:8.24.0` has no LDAP): exit 3 before connecting when `-u` gives an empty user name (`""`, `:`, `:p`, `::`,
`:AUTH=x`), with `ldaps://`, `--anyauth`, `--digest`, `--ssl-reqd` and a proxy too; a netrc entry for the host, even with a password
only, makes it connect. The credentials alone cannot tell those apart, so `ITransferContext.UserNameGivenEmpty` (default `false`,
set by `TransferContextFactory`) says it. The built curl on Linux (SDK container) answers the same. Curl.Original.Protocol.Ldap
1032, Engine 3706, Protocol.Abstractions 2166, Conformance 4713 passed; the 11 new cases pass on Linux; no failing member among
the changed ones. Seen on the way, filed separately: `-v` writes `closing connection #-1` after a refused URL; curl 8.24.0 does not.


## Log

- 2026-12-23: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: be12cedc be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-24: Doing -> Done. CI run 51564410909 passed
