---
id: BL-6497
title: Fix fitness finding STD-342: Windows `-v` with `--pinnedpubkey`: line order and repeats differ from curl
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd342Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6497 — Fix fitness finding STD-342: Windows `-v` with `--pinnedpubkey`: line order and repeats differ from curl

## Goal

STD-342 from the outside fitness review of 2026-12-07T0124 no longer reproduces: Windows `-v` with `--pinnedpubkey`: line order and repeats differ from curl. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `STD-342`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `-v` TLS diagnostics, Windows build
- **Repro:** `curl-port -sv -o NUL --cacert root.pem --pinnedpubkey sha256//<leaf key hash> https://localhost:<p>/` against `openssl s_server` (TLS 1.3), and the same with a wrong hash.
- **Expected (System32 curl 8.23.0):** `*  public key hash: sha256//…` comes before `* schannel: added 1 certificate(s) from CA file 'root.pem'`; the hash line is printed again after each `renegotiating SSL/TLS connection`; with a wrong pin there is no "added" line.
- **Actual:** the hash line comes after "added … from CA file" and after "connection hostname … validated"; it is not repeated; with a wrong pin "added 1 certificate(s)" is printed.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs`, and the pin step in `ServerCertificateVerification` (`JudgesPinnedPublicKeyBeforeVerification`).
- **Acceptance check:** the `-v` lines of both repros appear in curl's order.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the `-v` lines of both repros appear in curl's order.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd342Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: curl's Schannel build checks `--pinnedpubkey` before it loads the `--cacert` file, and checks it again at each renegotiation. Curl printed the ` public key hash:` line after the `added N certificate(s) from CA file` and host name lines, never at a renegotiation, and still printed the `added` line when the pin was refused.

Measured with System32 curl 8.23.0 (Schannel) against `openssl s_server -www -tls1_3` (`--ssl-no-revoke`, since without it the root's unknown revocation status ends the handshake at exit 60 after the hash and `added` lines): good pin gives `ALPN: curl offers`, ` public key hash:`, `added 1 certificate(s)`, `connection hostname ... validated`, `ALPN: server did not agree`; each `renegotiating SSL/TLS connection` is followed by ` public key hash:` then `reusing certificate store from cache`; a wrong pin gives `ALPN: curl offers`, ` public key hash:`, `SSL: public key does not match pinned public key` twice, and no `added` line.

Fix: `TransferEventInfoText` prints the hash before the Schannel verification lines; `SchannelRenegotiationText` prints it after `renegotiating`; `SslStreamTlsProvider.ReportFailedHandshake` and `HandBuiltTlsProvider.ReportFailedHandshake` name no CA file for a refused pin. Touched files beyond `touches`: those two providers (BL-6496 touches `ServerCertificateVerification.cs`, not these).

Tests: `FitnessStd342Tests` (Output) and `*.PinRefusedBeforeCaFile.cs` partials for both providers (Networking). After the fix Curl's `-v` lines match curl's for the good pin, the wrong pin and the renegotiation. Not verified: the first `Measure-CodeQuality -Library Curl.Networking.UnitLibrary` run had a test fail under heavy machine load; the rerun passed with 0 failing members. Curl offers `h2,http/1.1` where System32 curl offers `http/1.1` only (that build has no HTTP/2); unrelated.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: 19e001ca 657152f3 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. Hash line now precedes the CA file lines, repeats at renegotiation, and a refused pin prints no added line, as System32 curl 8.23.0
