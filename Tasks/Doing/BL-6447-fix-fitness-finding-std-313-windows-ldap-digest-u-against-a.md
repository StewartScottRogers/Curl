---
id: BL-6447
title: Fix fitness finding STD-313: Windows LDAP `--digest -u` against a non-AD server: different bind sequence and error text
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapAuthenticatedBind.cs, Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd313Tests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6447 — Fix fitness finding STD-313: Windows LDAP `--digest -u` against a non-AD server: different bind sequence and error text

## Goal

STD-313 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows LDAP `--digest -u` against a non-AD server: different bind sequence and error text. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-313`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs, mock and OpenDJ) · **Area:** LDAP bind, Windows build
- **Servers:** a Python LDAP mock on `127.0.0.1:21200` that answers a DIGEST-MD5 SASL bind with saslBindInProgress (14) and the challenge `realm="mock",nonce="OA6MG9tEQGm2hh",qop="auth",charset=utf-8,algorithm=md5-sess`, and logs every request; OpenDJ 5.2.0 on `127.0.0.1:21389` with a user `alice` / `alicepw`.
- **Repro:** `curl-port -sS --digest -u bob:secret "ldap://127.0.0.1:21200/dc=mock??base"` and `curl-port -sS --digest -u alice:alicepw "ldap://127.0.0.1:21389/dc=example,dc=com?ou?one"`
- **Expected (System32 curl 8.23.0):** against the mock, rootDSE reads (`supportedCapabilities`, `supportedSASLMechanisms`) then a DIGEST-MD5 bind, twice, and `curl: (38) LDAP local: bind via ldap_win_bind Local Error`; against OpenDJ, `curl: (38) LDAP local: bind via ldap_win_bind Server Down`.
- **Actual:** one DIGEST-MD5 bind, no rootDSE reads, no second attempt, then `curl: (38) LDAP local: bind via ldap_win_bind Operations Error` on both. Samba AD matches curl.
- **Likely location:** `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitLibrary/LdapAuthenticatedBind.cs` (digest path) and `LdapDigestMd5Bind.cs`.
- **Acceptance check:** the mock repro prints `bind via ldap_win_bind Local Error` and the mock log shows the rootDSE reads before each of the two binds; the OpenDJ repro prints `Server Down`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the mock repro prints `bind via ldap_win_bind Local Error` and the mock log shows the rootDSE reads before each of the two binds; the OpenDJ repro prints `Server Down`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ldap/Curl.Original.Protocol.Ldap.UnitTests/FitnessStd313Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 4580ea1a cea39455 06ae493a efc6e1b7.
