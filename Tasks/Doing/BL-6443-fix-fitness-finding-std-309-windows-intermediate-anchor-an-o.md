---
id: BL-6443
title: Fix fitness finding STD-309: Windows, intermediate anchor: an OCSP response signed with md5WithRSAEncryption is treated as unknown; CryptoAPI accepts it
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/OcspSignatureAlgorithm.cs, Security/Tls/Curl.Tls.UnitTests/FitnessStd309Tests.cs]
requirement: none
created: 2026-12-05
completed:
---
# BL-6443 — Fix fitness finding STD-309: Windows, intermediate anchor: an OCSP response signed with md5WithRSAEncryption is treated as unknown; CryptoAPI accepts it

## Goal

STD-309 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows, intermediate anchor: an OCSP response signed with md5WithRSAEncryption is treated as unknown; CryptoAPI accepts it. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-309`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 runs) · **Area:** HTTPS AIA OCSP, Windows build. The port is the stricter one here; this is reported for parity, and keeping the refusal is acceptable if it is recorded.
- **Setup:** a leaf `ps_md5` under `intOC3`, AIA OCSP pointing at a static responder that serves a "good" response built with `openssl ocsp -index idx.txt -CA intOC3.pem -rsigner intOC3.pem -rkey intOC3.key -issuer intOC3.pem -cert ps_md5.pem -respout ps_md5 -ndays 1 -resp_no_certs -rmd md5`. The leaf is served on 20407 with `-cert_chain intOC3.pem`.
- **Repro:** `curl-port -sS --cacert intOC3.pem https://localhost:20407/`
- **Expected (System32 curl 8.23.0):** the page, exit 0.
- **Actual:** `curl: (60) schannel: the revocation status is unknown`, exit 60.
- **Likely location:** `Security/Tls/Curl.Tls.UnitLibrary/OcspSignatureAlgorithm.cs` has no MD5 rule.
- **Acceptance check:** the repro exits 0, or an ADR records the decision to keep refusing MD5-signed OCSP responses.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro exits 0, or an ADR records the decision to keep refusing MD5-signed OCSP responses.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Security/Tls/Curl.Tls.UnitTests/FitnessStd309Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 76f3146c 14a85fcc 06ae493a efc6e1b7.
