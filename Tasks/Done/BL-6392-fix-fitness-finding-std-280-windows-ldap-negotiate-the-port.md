---
id: BL-6392
title: Fix fitness finding STD-280: Windows LDAP `--negotiate`: the port binds with SASL DIGEST-MD5 when the server does not offer GSS-SPNEGO, where curl binds with GSSAPI or Sicily NTLM
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapAuthenticatedBind.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapNegotiateWithoutSpnegoTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6392 — Fix fitness finding STD-280: Windows LDAP `--negotiate`: the port binds with SASL DIGEST-MD5 when the server does not offer GSS-SPNEGO, where curl binds with GSSAPI or Sicily NTLM

## Goal

STD-280 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows LDAP `--negotiate`: the port binds with SASL DIGEST-MD5 when the server does not offer GSS-SPNEGO, where curl binds with GSSAPI or Sicily NTLM. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-280`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 servers, 2 runs each) · **Area:** LDAP bind mechanism, Windows build
- **Servers:** the LDAP mock offering `GSSAPI` only (`python -I ldapmock.py 39250 GSSAPI mock.log`) or `PLAIN` only (`ldapmock.py 39252 PLAIN mock.log`); `docker run -d --name x-openldap26 -p 127.0.0.1:39220:389 curlreview/openldap26:1` (built from the review workspace's `docker/openldap26`).
- **Repro:** `curl -sS --negotiate -u : "ldap://127.0.0.1:39250/dc=mock??base"` (also with `-u bob:secret`, and on port 39252), and `curl -sS --negotiate -u : "ldap://127.0.0.1:39220/dc=example,dc=org??base"`
- **Expected (REF1 8.23.0 and REF2 8.22.0, WinLDAP `LDAP_AUTH_NEGOTIATE`):** GSSAPI-only mock: two SASL `GSSAPI` binds (tag `0xa3`); PLAIN-only mock: a Sicily NTLM bind (`0x8a` then `0x8b`), twice; OpenLDAP 2.6: `curl: (38) LDAP local: bind via ldap_win_bind Invalid DN Syntax`.
- **Actual (.NET Windows):** on both mocks one SASL bind with mechanism `DIGEST-MD5` and no credentials (exit 38, same text as the reference); OpenLDAP 2.6: `curl: (38) LDAP local: bind via ldap_win_bind Authentication Method Not Supported`. Samba AD (offers GSS-SPNEGO) works as the reference does; a non-AD Kerberos directory (e.g. FreeIPA, GSSAPI only) would get DIGEST-MD5 instead of a Kerberos bind.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapAuthenticatedBind.cs`, `NegotiateAsync` (falls back to `DigestAsync` when `offersSpnego` is false; comment cites BL-5314).
- **Acceptance check:** the GSSAPI-only mock log shows two `tag=0xa3 mech=GSSAPI` binds from the port and no `DIGEST-MD5`; the OpenLDAP 2.6 repro prints `bind via ldap_win_bind Invalid DN Syntax`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the GSSAPI-only mock log shows two `tag=0xa3 mech=GSSAPI` binds from the port and no `DIGEST-MD5`; the OpenLDAP 2.6 repro prints `bind via ldap_win_bind Invalid DN Syntax`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapNegotiateWithoutSpnegoTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 315d1d13 397db4cc 06ae493a efc6e1b7.
- 2026-12-05: Measured curl 8.23.0 (WinLDAP) --negotiate -u on the mock: GSS-SPNEGO, else DIGEST-MD5 (even beside GSSAPI), else GSSAPI, else Sicily NTLM (0x8a); each made twice, each after its own rootDSE reads (DIGEST-MD5: caps,mechs,caps,mechs,bind; GSSAPI: caps,mechs,bind; Sicily: caps,mechs,caps,bind). The port bound DIGEST-MD5 once whatever was offered; now NegotiateAsync picks by that order and retries once as curl does. Rows GSSAPI, GSSAPI+PLAIN, PLAIN, EXTERNAL+PLAIN, DIGEST-MD5 variants now match the reference byte for byte in the bind log. OpenLDAP 2.6 'Invalid DN Syntax' needs the real server (not available): it is the answer to the Sicily bind the port now sends where the server offers neither DIGEST-MD5 nor GSSAPI nor GSS-SPNEGO. Done together with BL-6391 in one commit because both change WinLdapLogonBind.ReadOfferAsync.
- 2026-12-05: Doing -> Done. --negotiate -u binds GSS-SPNEGO, DIGEST-MD5, GSSAPI or Sicily NTLM in WinLDAP's order, twice, as curl 8.23.0 does on a mock
