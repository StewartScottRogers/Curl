---
id: BL-6395
title: Fix fitness finding STD-284: `-v` with the default revocation check omits "added N certificate(s) from CA file" and "reusing certificate store from cache"
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs, CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs, Transfer/Networking/Curl.Networking.UnitTests/SchannelCaCertificateCountVerboseTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6395 — Fix fitness finding STD-284: `-v` with the default revocation check omits "added N certificate(s) from CA file" and "reusing certificate store from cache"

## Goal

STD-284 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `-v` with the default revocation check omits "added N certificate(s) from CA file" and "reusing certificate store from cache". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `STD-284`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (4 servers, 2 runs each) · **Area:** `-v` TLS diagnostics, Windows build
- **Repro:** `curl -sv --cacert ossl-ca.crt https://localhost:39112/hello.txt -o out.tmp 2>&1 | findstr schannel` (server: `curlreview/openssl-tls:1` from the review workspace's `docker/openssl-tls`, run as its README says with the TLS 1.2 listener published on `127.0.0.1:39112`; CA from `docker cp <container>:/pki/ca.crt ossl-ca.crt`); same for any `--cacert` run with revocation checking on, e.g. step-ca `--cacert ca/intermediate_ca.crt https://localhost:39073/x`, or with `--ssl-revoke-best-effort`.
- **Expected (REF1 8.23.0):** `* schannel: added 1 certificate(s) from CA file 'ossl-ca.crt'`, `* schannel: connection hostname (localhost) validated against certificate name (localhost)`, and for each TLS 1.3 ticket `* schannel: reusing certificate store from cache` plus the validated line again.
- **Actual (.NET Windows):** only the single "validated" line. With `--ssl-no-revoke` the port prints all lines, identical to REF1.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/SslStreamTlsProvider.cs`: `CaCertificateCount = CustomTrustCertificateCount(chainPolicy)` reads `chainPolicy?.CustomTrustStore.Count`, null/0 on the revocation-checking path; output in `CommandLine/Output/Curl.Output.UnitLibrary/SchannelVerificationText.cs` and `SchannelRenegotiationText.cs`.
- **Acceptance check:** the repro without `--ssl-no-revoke` shows `* schannel: added 1 certificate(s) from CA file 'ossl-ca.crt'` and `* schannel: reusing certificate store from cache`, as REF1 does.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro without `--ssl-no-revoke` shows `* schannel: added 1 certificate(s) from CA file 'ossl-ca.crt'` and `* schannel: reusing certificate store from cache`, as REF1 does.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/SchannelCaCertificateCountVerboseTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 9994074d 7200fb71 06ae493a efc6e1b7.
- 2026-12-05: Measured on this machine with `--ssl-revoke-best-effort --cacert ca.crt` (default revocation checking) against openssl s_server -tls1_3 and -tls1_2, curl 8.23.0 vs Curl. Reference: `added 1 certificate(s) from CA file`, `connection hostname (localhost) validated ...`, and for each of the two tickets `remote party requests renegotiation`, `reusing certificate store from cache`, `validated` again. Before the fix Curl omitted the added and reusing lines. Cause: --cacert with revocation checking routes to the hand-built client (TlsClientRouting stapled-revocation row), whose handshake event carried no CA file or count. Now HandBuiltTlsProvider reports both and names the handshake in each ticket message. After: Curl output equals the reference for those lines on both servers.
- 2026-12-05: Doing -> Done. Fixed; tests pass
