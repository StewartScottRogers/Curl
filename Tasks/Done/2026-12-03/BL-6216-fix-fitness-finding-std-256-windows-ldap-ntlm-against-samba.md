---
id: BL-6216
title: Fix fitness finding STD-256: Windows LDAP --ntlm against Samba AD: Timeout instead of Unavailable
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Original.Protocol.Ldap.UnitLibrary/LdapBind.cs, Curl.Original.Protocol.Ldap.UnitLibrary/WinLdapResultText.cs, Curl.Original.Protocol.Ldap.UnitTests/WinLdapNtlmUnavailableTextTests.cs]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6216 — Fix fitness finding STD-256: Windows LDAP --ntlm against Samba AD: Timeout instead of Unavailable

## Goal

STD-256 from the outside fitness review of 2026-12-02T1448 no longer reproduces: Windows LDAP --ntlm against Samba AD: Timeout instead of Unavailable. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed · **Area:** LDAP bind error text, Windows build.
- **Server:** `docker run -d --privileged --name sambadc -h dc1 -e DOMAIN=REVIEW.TEST -e DOMAINPASS='Passw0rd!Review' -e HOSTIP=127.0.0.1 -e INSECURELDAP=true -p 127.0.0.1:42391:389 nowsci/samba-domain:20261101025201`
- **Repro:** `curl -sS -u "Administrator:Passw0rd!Review" --ntlm "ldap://127.0.0.1:42391/dc=review,dc=test?cn?base"` (also `--digest`).
- **Expected (REF1 8.22):** `curl: (38) LDAP local: bind via ldap_win_bind Unavailable`.
- **Actual (.NET Windows):** `curl: (38) LDAP local: bind via ldap_win_bind Timeout`.
- **Likely location:** `Curl.Original.Protocol.Ldap.UnitLibrary/LdapBind.cs` / `WinLdapResultText`.
- **Acceptance check:** the repro prints `…ldap_win_bind Unavailable`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] the repro prints `…ldap_win_bind Unavailable`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Original.Protocol.Ldap.UnitTests/WinLdapNtlmUnavailableTextTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Reproduced with the finding's Samba AD image (nowsci/samba-domain:20261101025201, started locally): curl 8.23.0 (Git for Windows, WinLDAP) prints `Unavailable` for `-u --ntlm`; this Curl printed `Timeout`. A raw probe of the Sicily negotiate bind (tag 0x8a) showed Samba closes the connection without a reply, so a closed server on the Sicily NTLM bind now maps to Unavailable (LdapAuthenticatedBind.LostBindResultCode); a reply that is not a BindResponse stays Timeout. Measured on the same server: `--digest` gives `Operations Error` and `--negotiate` binds, on both binaries, so they already match (the finding's `--digest` claim does not reproduce). DIGEST-MD5 and negotiate closes keep Timeout (unmeasured). Tests: WinLdapNtlmUnavailableTextTests; LdapAuthSchemeBindTests close case narrowed to Digest. Ldap.UnitTests 974 passed, Curl.Console.UnitTests LDAP filter 4 passed, solution build 0 warnings 0 errors.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: e841acbf 98f8cf89 06ae493a efc6e1b7.
- 2026-12-02: Doing -> Done. STD-256 fixed: closed Sicily NTLM bind reports Unavailable; verified against Samba AD
