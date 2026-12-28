---
id: BL-7451
title: Memcached: log in with -u, and memcacheds:// over TLS
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7450]
touches: [Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Client, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Login, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Internals.md, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitTests/Client, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitTests/Login, Documentation/Protocols.md, README.md, Hosts/Curl/Curl.Console.UnitTests/MemcachedsCommandLineTests.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/Memcached, Documentation/Conformance/Extended/CurlSurface-Transfer-Memcached.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7451 — Memcached: log in with -u, and memcacheds:// over TLS

## Goal

`-u user:password` logs in only where the server asks for it, and `memcacheds://` does the same over TLS.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Curl asks first with `version`, because a server without a login would store the password under the key `auth`, where everyone can read it. TLS and its options (`-k`, `--cacert`, `--cert`, `--key`) come from the shared TLS provider, as for `rediss://`.

## Acceptance criteria

- [x] L1 to L4 send exactly the bytes of the spec; a test proves that the password is never sent after a `VERSION` answer (L4), or after any answer other than `CLIENT_ERROR unauthenticated`.
- [x] The question is asked once on each new connection, and not again for the next URL on the same one.
- [x] A user name and password in the URL work as `-u` does. An empty one, or one with a space or a control character, is exit 67 before connecting.
- [x] The password appears in no `-v`, `--trace` or error text; a test looks for it.
- [x] `memcacheds://` uses TLS on port 11211. An untrusted certificate is exit 60 with nothing sent (C4); `-k` and `--cacert` make it work. `--ssl-reqd` with `memcached://` behaves as it does for `redis://`.
- [x] M1 to M17 give the same bytes inside TLS as over TCP.
- [x] Help, `--ai-help`, `Documentation/Protocols.md` and `README.md` name `memcacheds` and the login.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Built in commit b726292a80 (ADR-2000, "Login and TLS"); its CI run passed. Proof of each criterion, by test:

1. `MemcachedLoginTests` (`A_server_that_needs_no_login_never_gets_the_password`, `Any_other_answer_ends_the_transfer_with_the_password_unsent`), and cases L1 to L4 byte for byte in `MemcachedSpecificationCaseTests` (BL-7453).
2. `MemcachedProtocolHandlerTests.The_login_is_asked_about_only_on_a_new_connection`, `MemcachedsCommandLineTests.RunAsync_SeveralUrls_AsksOnceForTheConnection`.
3. `MemcachedsCommandLineTests.RunAsync_UserAndPasswordInTheUrl_LogInAsUDoes` and `RunAsync_CredentialsThatCannotBeSent_AreExit67BeforeConnecting`.
4. `MemcachedsCommandLineTests.RunAsync_Tracing_NeverShowsThePassword` (`-v`, `--trace`, `--trace-ascii`, login accepted and refused; output and error).
5. `MemcachedProtocolHandlerTests.Memcacheds_connects_with_TLS_on_port_11211` and `Ssl_reqd_is_refused` (the shared `SslRequiredRefusal`, as `redis://` uses); `MemcachedsTransferCases.UntrustedCertificate_IsExit60WithNothingSent` and `CertificateNamedByCacert_IsTrusted`; `-k` in `MemcachedSpecificationCaseTests`.
6. `MemcachedsTransferCases.Command_InsideTls_SendsAndWritesWhatItDoesOverTcp`, `MemcachedSpecificationCaseTests.CommandCases_InOrderOnOneCache_SendAndWriteTheTablesBytes`.
7. `MemcachedCommandLineTests.RunAsync_AiHelp_NamesTheSchemeAndItsCommands`; rows in `Documentation/Protocols.md` and `README.md`.
8. `Measure-CodeQuality.ps1`: the memcached library 100% line and branch, 65 members, 0 failing, worst CRAP 10.
9. The CI run of b726292a80 passed (macOS is left out while `SKIP_MACOS_TESTS` is true).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 91f3a87d d267058b 78d7ddd8 97c134ae 2c0c7c00 f2fcf954 20ba3a75 162f8b9f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52149492548 passed
