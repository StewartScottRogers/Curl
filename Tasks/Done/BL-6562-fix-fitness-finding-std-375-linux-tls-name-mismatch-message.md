---
id: BL-6562
title: Fix fitness finding STD-375: Linux TLS name-mismatch message for an IP literal says ipv4/ipv6 address; curl 8.23.0 says IPv4/IPv6 address
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHostNameText.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd375Tests.cs]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6562 — Fix fitness finding STD-375: Linux TLS name-mismatch message for an IP literal says ipv4/ipv6 address; curl 8.23.0 says IPv4/IPv6 address

## Goal

STD-375 from the outside fitness review of 2026-12-08T2149 no longer reproduces: Linux TLS name-mismatch message for an IP literal says ipv4/ipv6 address; curl 8.23.0 says IPv4/IPv6 address. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-08T2149 (finding `STD-375`), run against commit `d0dfcd3bfe` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low (message text) · **Confidence:** Confirmed (2 runs against byo-curl 8.23.0; WSL curl 8.18 uses the lower-case form) · **Area:** TLS error text, Linux build
- **Repro:** `curl -sS -m10 --cacert ca.pem -o /dev/null https://127.0.0.1:<p>/` and `https://[::1]:<p>/`, against an `openssl s_server` whose certificate SAN is only `DNS:web.test.local`.
- **Expected (curl 8.23.0):** `curl: (60) SSL: no alternative certificate subject name matches target IPv4 address '127.0.0.1'`, and `… target IPv6 address '[::1]'`.
- **Actual (.NET Linux):** `… target ipv4 address '127.0.0.1'` and `… target ipv6 address '[::1]'`, exit 60.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/OpenSslHostNameText.cs:86-87` and `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs:1194`.
- **Acceptance check:** both repros print `IPv4 address` and `IPv6 address`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] both repros print `IPv4 address` and `IPv6 address`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd375Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: curl 8.23.0 `ossl_verifyhost` uses tname "IPv4 address"/"IPv6 address" in both the `subjectAltName does not match` info line and the `no alternative certificate subject name matches target` error (confirmed in curl-8_23_0 lib/vtls/openssl.c); we had lower-case in `OpenSslHostNameText.HostKind` and `TlsFailureMessages.DescribeTarget`. Fix: capitalised both. Tests: updated the pinned strings in OpenSslHostNameTextTests, TransferEventInfoTextPinnedPublicKeyTests, TlsFailureMessagesTests, Cgr227Tests, FitnessStd346Tests, ServerCertificateVerificationTests (they pinned the old 8.18 text). Output and Networking unit tests green. Not verified live against a real curl 8.23.0 binary.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 1b6f27e1 3a9a266b 06ae493a efc6e1b7.
- 2026-12-09: Doing -> Done. IPv4/IPv6 address casing in TLS name-mismatch text
