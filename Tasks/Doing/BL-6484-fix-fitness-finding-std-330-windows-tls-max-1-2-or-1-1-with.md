---
id: BL-6484
title: Fix fitness finding STD-330: Windows `--tls-max 1.2` (or `1.1`) with no minimum also offers TLS 1.0 and TLS 1.1; curl keeps the floor at TLS 1.2 (or at the ceiling)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsVersionRange.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd330Tests.cs]
requirement: none
created: 2026-12-07
completed:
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

- [ ] `--tls-max 1.2` against 21010 and 21011 exits 35 with SEC_E_ALGORITHM_MISMATCH; `--tls-max 1.1` against 21011 exits 0; `--tlsv1.0 --tls-max 1.2` against 21010 exits 0.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd330Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 427109f4 7050238c 06ae493a efc6e1b7.
