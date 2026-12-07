---
id: BL-6484
title: Fix fitness finding STD-330: Windows `--tls-max 1.2` (or `1.1`) with no minimum also offers TLS 1.0 and TLS 1.1; curl keeps the floor at TLS 1.2 (or at the ceiling)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsVersionRange.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsProvider.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TlsClientOptions.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd330Tests.cs, Transfer/Networking/Curl.Networking.UnitTests/TlsVersionRangeTests.cs, Transfer/Networking/Curl.Networking.UnitTests/SslStreamTlsProviderTests.VersionRange.cs, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6484 — Fix fitness finding STD-330: Windows `--tls-max 1.2` (or `1.1`) with no minimum also offers TLS 1.0 and TLS 1.1; curl keeps the floor at TLS 1.2 (or at the ceiling)

## Goal

STD-330 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `--tls-max 1.2` (or `1.1`) with no minimum also offers TLS 1.0 and TLS 1.1; curl keeps the floor at TLS 1.2 (or at the ceiling). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-330`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (3 runs; the negotiated version read from the s_server page) · **Area:** TLS version range, Windows build · **Flag:** weakens security (deprecated protocol versions offered and accepted)
- **Servers:** `openssl s_server -www -tls1 -cipher DEFAULT@SECLEVEL=0 -cert leaf.pem -key leaf.key -cert_chain int.pem -accept 127.0.0.1:21010` (TLS 1.0 only), and the same with `-tls1_1` on 21011.
- **Repro:** `curl-port -sS --cacert root.pem --tls-max 1.2 https://localhost:21010/`; the same against 21011; the same with `-k`, and through `-x https://` or `-x http://` proxies; `curl-port -sS --cacert root.pem --tls-max 1.1 https://localhost:21010/`.
- **Expected (System32 curl 8.23.0 and Git for Windows curl 8.22.0 agree):** exit 35, `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.` Measured rule: without `--tlsv1.x`, the floor is min(TLS 1.2, ceiling): `--tls-max 1.1` connects only to TLS 1.1, `--tls-max 1.0` only to 1.0.
- **Actual:** exit 0; the page reports `Protocol : TLSv1` or `TLSv1.1`. `--tls-max 1.1` against the TLS 1.0 server also exits 0.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsVersionRange.cs`, `ToSslProtocols`: `minimum == SystemDefault` becomes `Tls10` whenever the ceiling is below 1.3. Its doc comment says this is what curl 8.22.0's Schannel build does, which the measurement contradicts.
- **Acceptance check:** `--tls-max 1.2` against 21010 and 21011 exits 35 with SEC_E_ALGORITHM_MISMATCH; `--tls-max 1.1` against 21011 exits 0; `--tlsv1.0 --tls-max 1.2` against 21010 exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] `--tls-max 1.2` against 21010 and 21011 exits 35 with SEC_E_ALGORITHM_MISMATCH; `--tls-max 1.1` against 21011 exits 0; `--tlsv1.0 --tls-max 1.2` against 21010 exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd330Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: `TlsVersionRange.ToSslProtocols` started an unset minimum at TLS 1.0 whenever the ceiling was below TLS 1.3, and `HandBuiltTlsProvider.ClientSettings.Tls12Minimum` did the same on the hand-built route (the `--cacert` + revocation route), so `--tls-max 1.2` offered TLS 1.0 to 1.2. curl keeps the floor at min(TLS 1.2, ceiling).
- Fix: new `TlsVersionRange.DefaultMinimumUnder(ceiling)`; `ToSslProtocols` uses it (the old TLS 1.3 special case falls out of it), and `Tls12Minimum` uses `Tls12Maximum` for an unset minimum, which is the same value. The doc comments on `ToSslProtocols` and `TlsClientOptions.MinimumVersion` now say this. ADR-1550 records it and amends ADR-0138 and ADR-0886. The existing rows in `TlsVersionRangeTests` and `SslStreamTlsProviderTests.VersionRange` are updated to the measured range.
- Measured 2026-12-07 on Windows: `C:\Windows\System32\curl.exe` 8.23.0 against `openssl s_server -www -tls1|-tls1_1 -cipher DEFAULT@SECLEVEL=0`, with a self-made root and leaf. The leaf has no revocation info, so the exit-0 `--cacert` cases also take `--ssl-no-revoke`; without it, both binaries exit 60 with revocation unknown. After the fix Curl matches curl on all 13 cases. `--tls-max 1.2` (with `--cacert` and with `-k`) against 1.0 and 1.1: 35 SEC_E_ALGORITHM_MISMATCH. `--tls-max 1.1` against 1.0: 35 SEC_E_ALGORITHM_MISMATCH; against 1.1: 0, TLSv1.1. `--tls-max 1.0` against 1.0: 0; against 1.1: 35 SEC_E_UNSUPPORTED_FUNCTION. `--tlsv1.0 --tls-max 1.2` against 1.0 and 1.1: 0. Before the fix Curl exited 0 with TLSv1 or TLSv1.1 for `-k --tls-max 1.2`.
- Measured on Linux too: WSL Ubuntu curl 8.18.0 (OpenSSL 3.5.5) with `--ciphers DEFAULT@SECLEVEL=0` keeps the same floor. `--tls-max 1.2` against 1.0 and 1.1, and `--tls-max 1.1` against 1.0, exit 35 with `error:0A000102:SSL routines::unsupported protocol`; `--tls-max 1.1` against 1.1 and `--tls-max 1.0` against 1.0 exit 0. So the OpenSSL build had the same fault, and the same change fixes it. `FitnessStd330Tests` pins both builds on the hand-built route.
- Tests: `dotnet build Curl.slnx -warnaserror` clean; fast tests green in the projects that exercise TLS ranges, one at a time: Curl.Networking.UnitTests (5479 passed), Curl.Engine.UnitTests (3441), Curl.Console.UnitTests (3691), Curl.Cli.UnitTests (4614) and Curl.Output.UnitTests (922). The rest of the solution is left to CI.
- Not measured: Curl itself on Linux or macOS (lanes test only on Windows; CI runs the unit tests there), and the `-x https://` and `-x http://` proxy repros (no proxy server was stood up). The origin handshake through a proxy tunnel uses the same providers and range code. curl has no `--proxy-tls-max`.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 427109f4 7050238c 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. --tls-max below 1.3 with no minimum now starts at min(TLS 1.2, ceiling), as curl 8.23.0 and 8.18.0 do (STD-330)
