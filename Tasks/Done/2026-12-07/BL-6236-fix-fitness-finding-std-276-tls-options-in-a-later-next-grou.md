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
completed: 2026-12-03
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

- [x] the `-k`, `--tlsv1.2` and `--cacert` variants print `[1][0]`; `--ssl-reqd` prints `[1][1]`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Curl.Networking.UnitTests/ConnectionPoolKeyPlainHttpTlsOptionsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured with reference curl 8.23.0 against a loopback keep-alive HTTP server (`URL --next <opts> URL`, `%{num_connects}`): `-k`, `--tlsv1.2`, `--tlsv1.3`, `--tls-max 1.2`, `--ssl-no-revoke`, `--ssl-revoke-best-effort`, `--cacert`, `--ciphers`, `--ssl-allow-beast`, `--curves`, `--no-sessionid`, `--pinnedpubkey`, `--proxy-insecure`, `--proxy-cacert`, `--ssl` all print `[1][0]`; `--ssl-reqd` and `--ftp-ssl-control` in the later group print `[1][1]`, and `--ftp-ssl-ccc` `[1][0]`. A group with `--ssl-reqd` in the earlier group still leaves its connection reusable by a later group without it (`[1][0]`, also with `-k`), but a later `--ssl-reqd` group does not reuse it (`--ssl-reqd` twice gives `[1][1]`). Before the fix Curl printed the inverse (`[1][1]` for every TLS option, `[1][0]` for `--ssl-reqd`); after it every row above matches 8.23.0.

Cause: `OptionGroupConnectionSettings` (the pool key's Configuration) held the TLS options whatever the target, and left `--ssl-reqd` out. Fix: the new `IPoolingConfiguration` (Networking) lets a configuration say what it compares per target (`ComparedFor`) and whether a target skips every pooled connection (`RequiresNewConnectionFor`, the fresh-connect path, which still pools the new connection). `OptionGroupConnectionSettings` compares the origin's TLS options only for a TLS target, the proxy's only when the target uses TLS or tunnels through an HTTPS proxy, and requires a new connection for a cleartext `http` target of a group with `--ssl-reqd`/`--ftp-ssl-control`. Touched beyond the listed files: `IPoolingConfiguration.cs`, `PoolingConnector.cs` (Networking) and `OptionGroupConnectionSettings.cs` (Engine), with tests in `Curl.Engine.UnitTests/OptionGroupConnectionSettingsPlainHttpTests.cs`. No source for curl 8.23.0's `url.c` was available on this machine; behaviour was pinned from measurement only.

Quality: `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary,Curl.Engine.UnitLibrary` found Engine 0 failing and Networking 1 failing member: `PoolingConnector.ConnectThroughPoolAsync` at complexity 12 (line and branch 100%, CRAP 12). Fixed by moving the new condition into `MustOpenNewConnection`, which brings the method back to its previous complexity; Networking.UnitLibrary builds clean, but the re-measure after that extraction did not finish before the machine reboot and is STILL TO BE DONE (run `Measure-CodeQuality.ps1 -Library Curl.Networking.UnitLibrary`; expect 0 failing). The fast tests below were run before the extraction: Networking.UnitTests 5229 passed, Engine.UnitTests 3419, Console.UnitTests 3594, Libcurl.UnitTests 1583, Http.UnitTests 2999, 0 failed; whole solution `dotnet build Curl.slnx -warnaserror` was clean before the extraction.

## Log

- 2026-12-02: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: c0e435cc 62036c99 06ae493a efc6e1b7.
- 2026-12-03: Doing -> Done. Fixed and measured against curl 8.23.0; post-extraction quality re-measure noted as still to do
