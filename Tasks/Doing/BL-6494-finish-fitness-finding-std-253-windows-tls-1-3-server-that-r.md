---
id: BL-6494
title: Finish fitness finding STD-253: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs]
requirement: none
created: 2026-12-07
completed:
---
# BL-6494 — Finish fitness finding STD-253: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl

## Goal

the remaining part of STD-253 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows TLS 1.3 server that refuses the client certificate: the exit-56 text differs from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-253`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This finding was filed before from report 2026-12-05T1410 and is only partly fixed; the remaining part is below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (3 of 3 runs) · **Area:** TLS error text, Windows build
- **What is fixed:** the `--ssl-no-revoke -k` form now matches.
- **What remains:** a Python TLS 1.3 server with `CERT_REQUIRED` (trusting a CA that did not issue the offered certificate).
- **Repro:** `curl-port -sS -o NUL --ssl-no-revoke --cacert root.pem --ssl-auto-client-cert https://localhost:<p>/`
- **Expected (System32 curl 8.23.0):** `curl: (56) Recv failure: Connection was aborted`
- **Actual:** `curl: (56) schannel: failed to read data from server: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.`
- **Likely location:** the read-failure mapping in `TlsFailureMessages.cs` for a connection aborted after a certificate_required alert on the SslStream path.
- **Acceptance check:** the repro prints `curl: (56) Recv failure: Connection was aborted`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [ ] the repro prints `curl: (56) Recv failure: Connection was aborted`.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd253Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 9b67970e 56ffd088 06ae493a efc6e1b7.
