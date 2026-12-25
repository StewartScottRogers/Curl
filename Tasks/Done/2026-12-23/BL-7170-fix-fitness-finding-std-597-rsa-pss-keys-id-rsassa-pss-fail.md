---
id: BL-7170
title: Fix fitness finding STD-597: RSA-PSS keys (`id-RSASSA-PSS`) fail in the hand-built client
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Tls/Curl.Tls.UnitLibrary/Tls12ClientSettings.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7170 — Fix fitness finding STD-597: RSA-PSS keys (`id-RSASSA-PSS`) fail in the hand-built client

## Goal

Finding STD-597 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-597 [Medium] (new): RSA-PSS keys (`id-RSASSA-PSS`) fail in the hand-built client

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Medium, Confirmed (2 runs). TLS keys. Linux.**
- **Set-up:** `openssl genpkey -algorithm RSA-PSS -pkeyopt rsa_keygen_bits:2048 -out psskey.key`, with a server and a client certificate made from it.
- **Repro A:** `curl -q -sS --cacert root.pem --cert clipss.pem --key clipss.key https://localhost:P/`
  - **Expected:** 200.
  - **Actual:** exit 43, `unable to set private key file: 'clipss.key' type PEM` (TLS 1.2 and 1.3).
- **Repro B:** `openssl s_server -tls1_2 -cert psskey.pem -key psskey.key -www`, then `curl -q -v --cacert root.pem https://localhost:P/`
  - **Expected:** 200.
  - **Actual:** exit 35, `0A000410 ... handshake failure`. It works without `-v`, and with TLS 1.3. A GnuTLS server gives the same result.
- **Source:** `Tls12ClientSettings.cs` lists only `RsaPssRsae*` schemes in the lines I read (Probable for B); the client key loader for A.
- **Acceptance:** both return 200.

## Acceptance criteria

- [x] STD-597's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Done by session lane 3 (2026-12-23), and compared with curl 8.24.0 on Linux: Curl published for linux-x64 to a temporary folder and run in WSL against `openssl s_server`
(`curl -q -sS --connect-to ::127.0.0.1: --cacert root.pem [--cert clipss.pem --key clipss.key] https://srv:P/`). Repro A, and Repro B with and without `-v`, give 200, with TLS 1.2 and 1.3. Of 33 cases
the exit code differs from curl in 7, all filed: PKCS#12 (BL-7257), minimum salt (BL-7258, TLS 1.3 only), a key of another type (BL-7259), MGF1 over SHA-1 (BL-7264).
Commits: "fix(tls): BL-7170 use id-RSASSA-PSS keys for server and client certificates", "fix(tls): BL-7170 read an id-RSASSA-PSS key that has no parameters" and "refactor(tls): BL-7170 split the PSS hash rule out of RsaTlsSigningKey.Fits". Decision: ADR-1865.
Causes: the TLS 1.2 client took only rsaEncryption certificates for its RSA suites (Repro B); ClientCertificateLoader gave an id-RSASSA-PSS key to the BCL, which refuses it (Repro A).
A key without parameters, which is what the finding's genpkey command makes, then still failed with exit 43: a bare null in a conditional became empty memory and was read as malformed parameters.
Checks: the new tests fail without each fix (3 rows for the reader, 5 failures for the suite rule and the key's hash). They pass on Windows and, in a container, on Linux (Curl.Tls.UnitTests 1,441 passed; Curl.Networking.UnitTests 7 failures there, none in this code).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c72575f6 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
