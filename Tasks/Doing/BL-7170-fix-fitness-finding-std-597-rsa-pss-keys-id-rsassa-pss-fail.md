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
completed:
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

- [ ] STD-597's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Handoff (2026-12-23, before a reboot). Code and unit tests are written, in the local commit "fix(tls): BL-7170 ..." on the lane 3 work branch. NOTHING is
built or tested yet. Causes: the TLS 1.2 client refused an id-RSASSA-PSS certificate, and ClientCertificateLoader gave such keys to the BCL.
Next step: build and test Curl.Tls.UnitTests and Curl.Networking.UnitTests, run the gates for both libraries, update their Internals.md, and compare a
Linux build with `handoff/lane-3/pss/ref.txt` (`gen.sh`, `srv.sh`, `run.sh`; run the containers with `--user 0`).
Still to check or file: PKCS#12 with a PSS key, a minimum salt restriction, exit 58 where the key type differs from the certificate's (Curl gives 43, read
only), and the LibreSSL hello profile, which lacks 0x080b, 0x080a and 0x0809 that curl 8.24.0 offers.

Update (2026-12-23, later, lane 3): rebased and built with -warnaserror. Curl.Tls.UnitTests pass (1,441). Curl.Networking.UnitTests: 2 of 6,694 fail, at least one of them
`LoadAsOpenSslBuild_WithAHandBuiltKey_GivesAClientCertificateThatSignsWithItsScheme` for an id-RSASSA-PSS key WITHOUT parameters (exit 43), which is the finding's own case.
Likely cause, read and not yet proved: in `HandBuiltPrivateKeyReader.ReadPrivateKeyInfo`, `cond ? ReadEncodedValue() : null` has the type `ReadOnlyMemory<byte>`, so "none" becomes
empty parameters, not null. Write `(ReadOnlyMemory<byte>?)null`. NOT ready to push. Gates, format, Internals.md and the Linux comparison are not done.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: c72575f6 be179a8f 06ae493a c271975f efc6e1b7.
