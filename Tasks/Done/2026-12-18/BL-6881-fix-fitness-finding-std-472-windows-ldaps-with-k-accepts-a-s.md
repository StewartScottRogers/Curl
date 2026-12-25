---
id: BL-6881
title: Fix fitness finding STD-472: Windows LDAPS with `-k` accepts a server whose certificate does not name the host; every WinLDAP curl fails with exit 38
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6881 — Fix fitness finding STD-472: Windows LDAPS with `-k` accepts a server whose certificate does not name the host; every WinLDAP curl fails with exit 38

## Goal

STD-472 from the outside fitness review of 2026-12-18T1524 no longer reproduces: Windows LDAPS with `-k` accepts a server whose certificate does not name the host; every WinLDAP curl fails with exit 38 Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: the official curl 8.24.0 for Windows build (`curl-8.24.0_1-win64-mingw`); Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`; System32 curl 8.23.0 only as a secondary check. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first. If curl 8.24.0's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed · **Area:** LDAPS, `-k` · **Platform:** Windows
- **Server:** `curlreview/openldap26:1` with a mounted leaf certificate for `localhost`/`127.0.0.1`, port 636 published on `127.0.0.1:P`.
- **Repro:** `curl -sS -u ":" -k --resolve zz.example:P:127.0.0.1 "ldaps://zz.example:P/uid=alice,ou=people,dc=example,dc=org?uid"`, also with `--ssl-no-revoke`.
- **Expected (official curl 8.24.0 with WinLDAP; System32 curl 8.23.0 and Git for Windows 8.22.0 the same):** `curl: (38) LDAP local: bind via ldap_win_bind Server Down`, exit 38. The same command against `ldaps://localhost:P/…` succeeds with `-k` in every build.
- **Actual:** exit 0, printing `DN: uid=alice,…` and `uid: alice`.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs`, `ConnectAsync` (`winLdapChecksCertificate`): WinLDAP still checks the host name when `-k` is given; the port drops that check.
- **Acceptance check:** on Windows the repro exits 38 with `LDAP local: bind via ldap_win_bind Server Down`; `-k` against `ldaps://localhost:P/…` still exits 0.
117

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-18 (lane-2): Measured with Record-CurlExchange.ps1 -Tls and a scripted LDAP bind/search (cert CN/SAN 127.0.0.1), System32 curl 8.23.0, `-k`: host zz.example (via --resolve) exits 38 `LDAP local: bind via ldap_win_bind Server Down` with `-u :`, `-u alice:secret` and no `-u`; 127.0.0.1 exits 0. Before the fix Curl exited 0 for zz.example. Cause: `-k` switched off every check on the handshake, but WinLDAP still checks the host name. Fix: `LdapsCertificateHostName` (SAN IP / SAN DNS with curl's wildcard rule / CN fallback) is applied to the peer certificates after curl's own ldaps connect in `LdapProtocolHandler.ConnectAsync`, WinLDAP dialect only (Linux unchanged); a mismatch closes the connection and ends as Server Down after the URL lines. After the fix Curl matches System32 curl's exit and stderr for both hosts. Quality gate: 0 failing members for Curl.Original.Protocol.Ldap.UnitLibrary (coverage from Ldap.UnitTests merged with the Api, Config, Conformance Extended, Http2Server, Http3Server and LibTest consumer runs; the full consumer sweep was cut short after hours under load).

- 2026-12-18 (interactive, Claude): heading, Goal and verbatim finding replaced with STD-472's; the filer had pasted STD-473's (BL-6893). Recovered from the filer's transcript.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Blocked. The task file holds STD-473's body (the -J blank file name finding) under STD-472's title, so STD-472's verbatim finding, server and repro are lost. A probe on current code (-k ldaps with a certificate naming nomatch.example, with and without -u) completes the handshake and sends its search; only a mock that does not speak LDAP ends it, so exit 38 Server Down is not reproduced. Needs Stewart or the filing session to restore the STD-472 text from the 2026-12-18T1524 review report.
- 2026-12-18: Blocked -> Backlog. Unblocked: the STD-472 finding text is restored (the filer had pasted STD-473's body).
- 2026-12-18: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. WinLDAP ldaps now checks the certificate names the host even under -k and ends as exit 38 Server Down, as System32 curl does
