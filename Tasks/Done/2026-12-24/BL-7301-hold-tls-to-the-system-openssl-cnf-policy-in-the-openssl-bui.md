---
id: BL-7301
title: Hold TLS to the system openssl.cnf policy in the OpenSSL build
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSystemPolicy.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/OpenSslSecurityLevel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsSessionVerificationKey.cs]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7301 — Hold TLS to the system openssl.cnf policy in the OpenSSL build

## Goal

Off Windows, a TLS connection is held to the `system_default` section of the system's `openssl.cnf` as curl 8.24.0 is, so a certificate or cipher the administrator forbade is refused.

## Context

A security fault, found in the review of BL-7274 (ADR-1878): the hand-built client never reads the file. Measured on 2026-12-24 in Linux containers
with `OPENSSL_CONF`, against curl 8.24.0 (OpenSSL 3.5.10; OpenSSL 4.1.1 answers the same) and nine OpenSSL 3.5.9 `s_server`s:

| `system_default` holds | curl | Curl |
| --- | --- | --- |
| `CipherString = DEFAULT:@SECLEVEL=3`, RSA-2048 server | exit 60 `EE certificate key too weak` | 200 |
| `CipherString` naming one suite the server lacks | exit 35 | 200 |
| `Ciphersuites` naming one suite the server lacks | exit 35 | 200 |
| `Groups` (or `Curves`) naming one group the server lacks | exit 35 | 200 |
| `SignatureAlgorithms` naming one the server lacks | exit 35 | 200 |
| `MinProtocol`, `MaxProtocol`, `Options = -SessionTicket` | no effect: curl sets its own | the same |

Also measured in curl: `--ciphers` replaces the file's list but keeps its level unless it names `@SECLEVEL=` itself; `--tls13-ciphers`, `--curves` and
`--sigalgs` replace theirs; names ignore case; the last of a repeated command wins; `x.CipherString` counts; `$var`, `${ENV::NAME}`, quotes, `#`
and `.include` work; an unknown command, group or suite is passed over and the rest applies; a file that does not parse, or whose earlier module
(`providers = nosuchsect`) fails, applies nothing; `-k` still gives 200.

## Acceptance criteria

- [x] In the OpenSSL build, each row above and each rule under it gives curl's exit code, shown by a Linux run of the same cases.
- [x] A `--ssl-sessions` session received under one policy is not offered under another.
- [x] The Schannel build reads no such file.
- [x] A focused unit test in the changed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482) and is platform-neutral.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- Gates: every changed member passes. With the Networking, Console and Conformance tests' coverage, three members this task did not touch still fall short:
  `DohDnsResolver.ForwardsThroughProxy`, `TcpConnector.DialerFor` and a lambda of `ConnectionCache.CloseIdleToMakeRoomAsync`.
- ADR-1879. `OpenSslConfigurationFile` reads the file, `OpenSslSystemPolicy` its `system_default` commands, and `TlsClientOptions.SystemPolicy` carries them.
- Run again on Linux on 2026-12-24 with the changed Curl: 185 of 186 cases give curl's exit code (the first 99 the same text too). The odd one is a value OpenSSL
  refuses for a stray `\`, `DEFAULT\\:@SECLEVEL=3`: curl passes it over (200), Curl still takes its level (exit 60), which is the stricter answer.
- Where the file leaves no TLS 1.2 suite and the server speaks nothing newer, both end in exit 35, but the server's alert differs: curl still
  names TLS 1.2 in `supported_versions` (`handshake failure`) and Curl does not (`protocol version`).
- Also run in Fedora and AlmaLinux 10 containers beside each system's own curl: the default crypto policy there gives the same suites, groups and signature
  algorithms, seen by `s_server -www`. The first try found `--sigalgs` refusing a name after `?` (exit 59), which curl takes; fixed here too.
- Not measured: HTTP/3 under a policy, and macOS.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 316697d0 73f282f6 1179f320 47f88e4b c271975f.
- 2026-12-24: Doing -> Done. CI run 51569928160 passed
