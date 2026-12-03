---
id: BL-6236
title: Fix fitness finding STD-276: TLS options in a later --next group stop reuse of a plain-HTTP connection, while --ssl-reqd does not
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Networking.UnitLibrary/ConnectionPoolKey.cs, Curl.Networking.UnitTests/ConnectionPoolKeyPlainHttpTlsOptionsTests.cs]
requirement: none
created: 2026-12-02
completed:
---
# BL-6236 — Fix fitness finding STD-276: TLS options in a later --next group stop reuse of a plain-HTTP connection, while --ssl-reqd does not

## Goal

STD-276 from the outside fitness review of 2026-12-02T1448 no longer reproduces: TLS options in a later --next group stop reuse of a plain-HTTP connection, while --ssl-reqd does not. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-02T1448, run against commit `12af970d99` (the `preview` release binaries, Windows x64 and Linux x64).

In the finding, .NET is this Curl (the `preview` release build), REF1 is Git for Windows `curl.exe` 8.22.0 (Schannel, WinLDAP), REF2 is WSL Ubuntu curl 8.18.0 (OpenSSL, nghttp2, OpenLDAP, libssh2, MIT krb5).

Curl is now retargeting to curl 8.23.0 (ADR-1528): where the finding quotes curl 8.22.0 or 8.18.0 output, re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and real servers in Docker (pinned images named below); rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (an extra connection; `%{num_connects}` and `%{local_port}` differ) · **Confidence:** Confirmed · **Area:** connection reuse with `--next`, Windows and Linux. Next to the STD-242 fix.
- **Server:** any HTTP/1.1 server on `127.0.0.1:P` with `/hello`.
- **Repro:** `curl -sS -o /dev/null -w "[%{num_connects}]" http://127.0.0.1:P/hello --next -k -o /dev/null -w "[%{num_connects}]\n" http://127.0.0.1:P/hello`; repeat with each of `--tlsv1.2`, `--tlsv1.3`, `--tls-max 1.2`, `--ssl-no-revoke`, `--ssl-revoke-best-effort`, `--cacert <file>`, `--ciphers AES`, `--ssl-allow-beast`, `--curves x25519`, `--no-sessionid`, `--pinnedpubkey sha256//x`, `--proxy-insecure`, and `--ssl-reqd` in place of `-k`.
- **Expected (REF1 8.22 and REF2 8.18):** `[1][0]` for every option except `--ssl-reqd`, which gives `[1][1]`.
- **Actual (.NET):** `[1][1]` for every TLS option listed; `[1][0]` for `--ssl-reqd`. Linux the same.
- **Likely location:** `Curl.Networking.UnitLibrary/ConnectionPoolKey.cs`: `Configuration` (the TLS settings) is compared even when `UseTls` is false. curl ignores TLS settings for a non-TLS connection but does count `--ssl-reqd`.
- **Acceptance check:** the `-k`, `--tlsv1.2` and `--cacert` variants print `[1][0]`; `--ssl-reqd` prints `[1][1]`.

The `touches` above are the review's "Likely location" files (checked to exist) plus the new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [ ] the `-k`, `--tlsv1.2` and `--cacert` variants print `[1][0]`; `--ssl-reqd` prints `[1][1]`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/ConnectionPoolKeyPlainHttpTlsOptionsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: c0e435cc 62036c99 06ae493a efc6e1b7.
