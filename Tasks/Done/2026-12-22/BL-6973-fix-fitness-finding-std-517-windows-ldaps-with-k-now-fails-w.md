---
id: BL-6973
title: Fix fitness finding STD-517: Windows: LDAPS with `-k` now fails when the certificate does not name the host; every WinLDAP curl succeeds (regression)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapsCertificateHostName.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6973 — Fix fitness finding STD-517: Windows: LDAPS with `-k` now fails when the certificate does not name the host; every WinLDAP curl succeeds (regression)

## Goal

Finding STD-517 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-517: Windows: LDAPS with `-k` now fails when the certificate does not name the host; every WinLDAP curl succeeds (regression)

- **Severity:** High. **Confidence:** Confirmed (12 certificates, 3 host names, up to 3 passes). **Area:** LDAPS `-k`. **Platform:** Windows.
- **Server:** `curlreview/openldap26:1`, port 636 published on `127.0.0.1:P`, with a mounted certificate whose SAN is only `other.example`.
- **Repro:**
  1. `curl -sS -u ":" -k "ldaps://localhost:P/uid=alice,ou=people,dc=example,dc=org?uid"`; the same with `ldaps://127.0.0.1:P/` and with `-u cn=admin,dc=example,dc=org:admin`.
  2. With a certificate for `localhost`: `curl -sS -u ":" -k "ldaps://foo.localhost:P/uid=alice,ou=people,dc=example,dc=org?uid"`
- **Expected (the official Windows curl 8.24.0 and Windows' own curl 8.23.0):** exit 0, printing `DN: uid=alice,…` and `uid: alice`.
- **Actual:** `curl: (38) LDAP local: bind via ldap_win_bind Server Down`, exit 38.
- **Cause:** WinLDAP does not check the name under `-k`. For `localhost` and `127.0.0.1` the reference builds accepted all 12 certificates, including CN=foo with no SAN.
  - `--resolve zz.example:P:127.0.0.1` fails in the reference builds because WinLDAP resolves the name itself and does not see `--resolve`.
  - Proof: plain `ldap://zz.example:P/…` with `--resolve`, which has no certificate at all, also exits 38 there (`bind via ldap_win_bind Unavailable`). The port exits 0 for that command.
- **Likely source:** `LdapsCertificateHostName.cs` and its use in `LdapProtocolHandler.ConnectAsync` (`Curl.Original.Protocol.Ldap.UnitLibrary`), added by BL-6881.
- **Acceptance check:** repros 1 and 2 exit 0 and print the entry. If the `--resolve` case is to stay at exit 38, it must depend on name resolution, not on the certificate.

**Filing note:** The review withdraws its earlier finding STD-472: BL-6881 fixed something that was not a defect, and that fix caused this one. Undo the BL-6881 change and correct any ADR or document that states its rule.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-517's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Measured 2026-12-21 against `curlreview/openldap26:1` with a certificate naming only `other.example`: official curl 8.24.0 (Windows), System32 curl 8.23.0 and Curl now agree (exit 0) for repros 1 and 2, and on 60 without `-k`. Before the fix Curl exited 38.
- BL-6881 is undone (ADR-1675). Its test file went with it; `LdapsUnnamedHostCertificateTests` pins the new behaviour (red before the revert). The stale "`-k` does not help" comment and an ADR-0166 line were corrected.
- `-k --resolve zz.example:P:127.0.0.1` now exits 0, where the references exit 38 because WinLDAP resolves the name itself. The acceptance check makes keeping it optional; it is the same for plain `ldap://` and is a follow-up.
- Quality: `Curl.Original.Protocol.Ldap.UnitLibrary` 100% line, 100% branch, 0 failing members; Ldap unit tests 1019 passed.

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: cb628299 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. WinLDAP ldaps under -k no longer checks the certificate name (1a2a69b557, ADR-1675). CI run 50991033337 (07c415bbbf) passed build, tests (Windows, Linux, macOS) and quality.
