---
id: BL-6445
title: Fix fitness finding STD-311: Windows `--cacert`: when the chain is both untrusted and expired, the port names the time error; curl names the trust error
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd311Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6445 — Fix fitness finding STD-311: Windows `--cacert`: when the chain is both untrusted and expired, the port names the time error; curl names the trust error

## Goal

STD-311 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows `--cacert`: when the chain is both untrusted and expired, the port names the time error; curl names the trust error. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-311`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs, https and ldaps) · **Area:** Schannel `--cacert` chain errors, Windows build
- **Servers (`openssl s_server -www`):** 21018 serves an expired leaf + int1 + root; 21011 serves an expired leaf + int1 only. `other-root.pem` is an unrelated self-signed root.
- **Repro:** `curl-port -sS -o NUL --cacert other-root.pem https://localhost:21018/` and the same for `https://localhost:21011/`
- **Expected (System32 curl 8.23.0):** 21018: `curl: (60) schannel: the certificate or certificate chain is based on an untrusted root`; 21011: `curl: (60) schannel: the certificate chain is incomplete`. "…is not time valid" appears only when the anchor is trusted.
- **Actual:** both give `curl: (60) schannel: this certificate or one of the certificates in the certificate chain is not time valid`. Also seen with `ldaps://` against a server whose chain carries an expired CA.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/TlsFailureMessages.cs`, `SchannelCaCertificateFileChainError(X509ChainStatusFlags)`, which checks `NotTimeValid` first. curl's order is revoked, partial chain, untrusted root, then not time valid.
- **Acceptance check:** the two repros print the "untrusted root" and "incomplete" texts.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the two repros print the "untrusted root" and "incomplete" texts.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd311Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: `TlsFailureMessages.SchannelCaCertificateFileChainError(X509ChainStatusFlags)` tested `NotTimeValid`
  first, so an expired certificate hid an untrusted root or an incomplete chain. Fix: order is now revoked,
  partial chain, untrusted root, then not time valid (then unknown revocation and the raw mask, as before).
- Measured (2026-12-06, Windows): Git's OpenSSL 3.5.9 built root -> int1 -> expired leaf (SAN localhost) and
  an unrelated other-root; `openssl s_server -www` on 21018 (leaf + int1 + root) and 21011 (leaf + int1).
  System32 curl 8.23.0 `--cacert other-root.pem`: 21018 exit 60 "...based on an untrusted root", 21011 exit 60
  "the certificate chain is incomplete"; `--cacert root.pem` (and int1.pem) on either: "...is not time valid".
  The built Curl.Console now prints the same first stderr line in all four cases (before the fix: "not time
  valid" for the two other-root cases).
- Not measured: ldaps:// (same message function), Linux and macOS (OpenSSL build, unchanged).
- Unit tests: `FitnessStd311Tests` pins the order on the status flags (platform-neutral).

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: 3d951902 eb742e68 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. Schannel --cacert chain error names untrusted root / incomplete chain before not time valid
