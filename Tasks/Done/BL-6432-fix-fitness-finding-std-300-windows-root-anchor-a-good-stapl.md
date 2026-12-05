---
id: BL-6432
title: Fix fitness finding STD-300: Windows, root anchor: a good stapled OCSP answer for the leaf hides an intermediate whose revocation status is unknown
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs, Transfer/Networking/Curl.Networking.UnitTests/FitnessStd300Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6432 — Fix fitness finding STD-300: Windows, root anchor: a good stapled OCSP answer for the leaf hides an intermediate whose revocation status is unknown

## Goal

STD-300 from the outside fitness review of 2026-12-05T1410 no longer reproduces: Windows, root anchor: a good stapled OCSP answer for the leaf hides an intermediate whose revocation status is unknown. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-300`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** High · **Confidence:** Confirmed (reviewer 2 runs direct and 1 through a proxy; orchestrator re-ran it 2 more times direct and once through the proxy) · **Area:** HTTPS and HTTPS-proxy revocation, Windows build · **Flag:** weakens security (the intermediate's revocation check is skipped)
- **PKI (any tool; the review used Python `cryptography`):**
  - A self-signed `root.pem` issues the intermediate `intCrlDead`, whose CRL distribution point is `http://127.0.0.1:20996/int.crl` (nothing listens there).
  - `intCrlDead` issues the leaf `sx_dead`: SAN `localhost` and `127.0.0.1`, AIA OCSP `http://127.0.0.1:20997/static/sx_dead`.
  - `sx_dead.staple.der` is a "good" OCSP response for `sx_dead`, signed directly by `intCrlDead`, valid for a day.
- **Servers:**
  - `openssl s_server -quiet -accept 127.0.0.1:20320 -cert sx_dead.pem -key sx_dead.key -cert_chain intCrlDead.pem -status_file sx_dead.staple.der -www`
  - A twin on 20330, the same but without `-status_file`.
- **Repro:**
  - `curl-port -sS -o NUL --cacert root.pem https://localhost:20320/`
  - `curl-port -sS -o NUL --proxy-cacert root.pem -x https://localhost:20320 http://target.invalid/`
- **Expected (`C:\Windows\System32\curl.exe` 8.23.0):** `curl: (60) schannel: the revocation status is unknown`, exit 60, direct and through the proxy. The twin without a staple gives the same. An intermediate actually listed on a reachable CRL gives "…has been revoked" (the port already matches that).
- **Actual:** exit 0 with empty stderr, direct and through the proxy. The twin without a staple exits 60 as expected, so only the staple path is wrong. The same happens when the intermediate's CRL URL answers 404, and when the intermediate has no CDP at all.
- **Likely location:** `Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.cs`, `WithoutUnavailableRevocationAGoodStapleAnswers`. When the staple is Good and the chain shows only "revocation unavailable" flags, it clears the revocation error for the whole chain. A staple answers only for the leaf: clear only the leaf element's `RevocationStatusUnknown`/`OfflineRevocation`, and keep failing when any intermediate's status is unknown.
- **Acceptance check:** `curl-port -sS -o NUL --cacert root.pem https://localhost:20320/` exits 60 with `curl: (60) schannel: the revocation status is unknown`; the same command with `--ssl-revoke-best-effort` exits 0; a leaf issued directly by the anchor, with a good staple, still exits 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] `curl-port -sS -o NUL --cacert root.pem https://localhost:20320/` exits 60 with `curl: (60) schannel: the revocation status is unknown`; the same command with `--ssl-revoke-best-effort` exits 0; a leaf issued directly by the anchor, with a good staple, still exits 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Networking/Curl.Networking.UnitTests/FitnessStd300Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

- Cause: `ServerCertificateVerification.WithoutUnavailableRevocationAGoodStapleAnswers` cleared
  `RemoteCertificateChainErrors` for the whole chain whenever the staple said good and the chain's
  only faults were "revocation unavailable" - including an intermediate's. A staple answers only
  for the server's own certificate. Fix: the new `AGoodStapleAnswersTheChain` also requires that no
  intermediate below the anchor (new seam `ReadIntermediatesBelowAnchorStatus`: chain elements after
  the leaf and before `AnchorIndexOf`) carries `RevocationStatusUnknown`/`OfflineRevocation`. The
  same rule now decides `RevocationCheckIncomplete`, so `--ssl-revoke-best-effort` accepting such a
  chain reports the check incomplete in the diagnostic log.
- Measured (2026-12-05, Windows): a throwaway PowerShell script (not committed) built the finding's
  PKI with Git's openssl (root -> intermediate with a dead CDP `127.0.0.1:20996` -> leaf with a dead
  AIA OCSP, staple signed by the intermediate; plus a leaf issued directly by the root with a good
  root-signed staple) and served it with `openssl s_server -status_file` (and a twin without a
  staple). `C:\Windows\System32\curl.exe` 8.23.0: staple and no-staple both exit 60
  `curl: (60) schannel: the revocation status is unknown`, direct and through `-x https://`
  (`--proxy-cacert`); `--ssl-revoke-best-effort` exit 0; direct-issued leaf with staple exit 0.
  Curl before the fix: exit 0 for the stapled case (direct and proxy); after the fix all nine cases
  match curl byte for byte on stderr and exit code.
- Not measured: the finding's variants with the intermediate's CRL answering 404 or with no CDP at
  all (the same code path: the intermediate's status is unknown either way), and Linux (the
  OpenSSL build never lets a staple answer revocation, `StapledRevocationStatus` returns null there).
- Unit tests: `FitnessStd300Tests` drives `Judge` through the seams (platform-neutral: the Schannel
  build's logic runs on every OS, as `Cgr014Tests` does) and builds a real root/intermediate/leaf
  chain with an expired intermediate or leaf to pin which elements the new seam reads.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 3a7dd99e 2328825a 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. A good staple answers only for the leaf: an intermediate with unknown revocation status now fails exit 60 as curl 8.23.0 does (measured)
