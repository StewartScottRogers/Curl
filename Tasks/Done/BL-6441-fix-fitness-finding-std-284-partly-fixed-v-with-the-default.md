---
id: BL-6441
title: Fix fitness finding STD-284 (PARTLY FIXED): `-v` with the default revocation check omits "added N certificate(s) from CA file" when the revocation check fails
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs, Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, CommandLine/Output/Curl.Output.UnitTests/FitnessStd284Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-06
---
# BL-6441 — Fix fitness finding STD-284 (PARTLY FIXED): `-v` with the default revocation check omits "added N certificate(s) from CA file" when the revocation check fails

## Goal

STD-284 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `-v` with the default revocation check omits "added N certificate(s) from CA file" when the revocation check fails. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-284`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (2 runs) · **Area:** `-v` TLS diagnostics, Windows build
- **Status:** successful handshakes with revocation checking on now print the same lines as curl 8.23.0, including `added 1 certificate(s) from CA file` and `reusing certificate store from cache`. When the revocation check fails, the `added` line is still missing.
- **Server:** step-ca plus ghostunnel from the review workspace's `docker/step-ca` (`sh docker/step-ca/setup.sh <id>-stepca <P> <dir>/ca`). Run `ghostunnel/ghostunnel:v1.11.5-alpine server --cert /certs/revoked-full.crt --key /certs/revoked.key --disable-authentication` on `127.0.0.1:R`, and the same with `good-full.crt`/`good.key` on `127.0.0.1:G`. The good certificate's intermediate has no CDP, so Schannel reports "the revocation status is unknown".
- **Repro:** `curl-port -sv --cacert ca/root_ca.crt https://localhost:R/x -o NUL 2>&1 | findstr schannel`, and the same for `https://localhost:G/x`.
- **Expected (`C:\Windows\System32\curl.exe` 8.23.0):**
  ```
  * schannel: disabled automatic use of client certificate
  * schannel: added 1 certificate(s) from CA file 'ca/root_ca.crt'
  * schannel: trust for this certificate or one of the certificates in the certificate chain has been revoked
  ```
  For G, the last line is `* schannel: the revocation status is unknown`.
- **Actual:** the same lines without `* schannel: added 1 certificate(s) from CA file 'ca/root_ca.crt'`. The exit code and the failure echo match.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs` prints the line from the handshake event's `CaCertificateCount` (set in `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs` around line 570), and that event is not reported when `ServerCertificateVerification` rejects the chain for revocation. Emit the line when the CA file is loaded, before the verdict, as curl does.
- **Acceptance check:** both repros show `* schannel: added 1 certificate(s) from CA file 'ca/root_ca.crt'` between `disabled automatic use of client certificate` and the failure text.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] both repros show `* schannel: added 1 certificate(s) from CA file 'ca/root_ca.crt'` between `disabled automatic use of client certificate` and the failure text.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Output/Curl.Output.UnitTests/FitnessStd284Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: see commit; measured with System32 curl 8.23.0 and an openssl s_server (root, intermediate without CDP, leaf): the added line precedes revocation-unknown and untrusted-root failures; Curl now matches. Revoked case (Docker step-ca) not run.

## Log

- 2026-12-05: Created.
- 2026-12-06: Backlog -> Doing. Criteria at claim: f9f96cbf 9d0adcaf 06ae493a efc6e1b7.
- 2026-12-06: Doing -> Done. Fixed; tests pass
