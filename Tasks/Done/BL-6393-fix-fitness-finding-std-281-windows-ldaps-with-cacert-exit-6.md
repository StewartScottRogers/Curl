---
id: BL-6393
title: Fix fitness finding STD-281: Windows `ldaps://` with `--cacert`: exit 60 with Schannel's raw text where curl gives exit 38 "Server Down" (matching CA) or its own exit-60 text (non-matching CA)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapsCacertBeforeWinLdapHandshakeTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6393 — Fix fitness finding STD-281: Windows `ldaps://` with `--cacert`: exit 60 with Schannel's raw text where curl gives exit 38 "Server Down" (matching CA) or its own exit-60 text (non-matching CA)

## Goal

STD-281 from the outside fitness review of 2026-12-04T2128 no longer reproduces: Windows `ldaps://` with `--cacert`: exit 60 with Schannel's raw text where curl gives exit 38 "Server Down" (matching CA) or its own exit-60 text (non-matching CA). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-281`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs; REF1 and REF2 agree) · **Area:** LDAPS trust error reporting, Windows build
- **Servers:** glauth with a self-signed `cert.pem` (SAN localhost, 127.0.0.1): `docker run -d --name x-glauth -v <review repo>/docker/glauth/config.cfg:/app/config/config.cfg:ro -v <certdir>:/app/tls:ro -p 127.0.0.1:39223:3894 glauth/glauth:v2.5.5`; openldap26 with ldaps on `127.0.0.1:39221`.
- **Repro:** `curl -sS --cacert cert.pem -u "cn=serviceuser,ou=svcaccts,dc=glauth,dc=com:mysecret" "ldaps://127.0.0.1:39223/dc=glauth,dc=com?mail?sub?(cn=johndoe)"` (`cert.pem` is the server's own certificate) and `curl -sS --cacert cert.pem -u ":" "ldaps://127.0.0.1:39221/dc=example,dc=org??base"` (a CA that does not match).
- **Expected (REF1 8.23.0):** matching CA: `curl: (38) LDAP local: bind via ldap_win_bind Server Down`, exit 38 (curl's own `--cacert` check passes, then WinLDAP's connection rejects the certificate); non-matching CA: `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`.
- **Actual (.NET Windows):** both: `curl: (60) schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`, exit 60. Without `--cacert` the port matches REF1.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapProtocolHandler.cs`, `WinLdapTargetOf` / `WinLdapConnectFailure` (curl's first, `--cacert`-aware check is not reproduced before WinLDAP's own handshake).
- **Acceptance check:** the first repro prints `curl: (38) LDAP local: bind via ldap_win_bind Server Down` (exit 38); the second prints `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first repro prints `curl: (38) LDAP local: bind via ldap_win_bind Server Down` (exit 38); the second prints `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/LdapsCacertBeforeWinLdapHandshakeTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 477838ec b520ec7b 06ae493a efc6e1b7.
- 2026-12-05: Measured on a PowerShell LDAPS mock (SslStream, self-signed cert, SAN 127.0.0.1): curl 8.23.0 (System32) with -u and --cacert: matching CA -> `curl: (38) LDAP local: bind via ldap_win_bind Server Down`; non-matching CA -> `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`; no --cacert -> `schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - ...` (unchanged). The port gave the raw SEC_E_UNTRUSTED_ROOT text for the first two because curl's own connection was forced to trust the Windows store alone. Fix: a handler flag TlsUsesCustomCertificateAuthority (set by EngineComposition from the origin's --cacert/--capath/blob via TlsClientOptionsMapping.NamesCertificateAuthority, wired at the engine and the Console's three dispatcher sites) makes -u over ldaps use curl's own connection with the options' trust, then WinLDAP's second connection. After the fix all three repros match the reference. The finding's glauth server (Docker) was not available; the mock stands in for it. It touches Engine, CurlComposition and the Ldap handler beyond the listed files because the CA option is not visible to the handler otherwise.
- 2026-12-05: Doing -> Done. ldaps with -u and --cacert checks the CA on curl's own connection first, then WinLDAP's own handshake (Server Down), as curl 8.23.0 does on a mock
