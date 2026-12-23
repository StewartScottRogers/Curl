---
id: BL-7035
title: Fix fitness finding EXT-254: `--mldsa-verify` refuses a normal chain that leaves out the root
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/MlDsaCertificates/Curl.Extension.MlDsaCertificates.UnitLibrary, Extended/Features/MlDsaCertificates/Curl.Extension.MlDsaCertificates.UnitTests, Transfer/Networking/Curl.Networking.UnitLibrary/TrustedCertificates.cs, Transfer/Networking/Curl.Networking.UnitLibrary/ServerCertificateVerification.TrustedCertificates.cs, Transfer/Networking/Curl.Networking.UnitTests/TrustedCertificatesTests.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7035 — Fix fitness finding EXT-254: `--mldsa-verify` refuses a normal chain that leaves out the root

## Goal

Finding EXT-254 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). EXT- findings are judged against the port's own help and ADRs and the protocol's specification, never against curl.

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### EXT-254: `--mldsa-verify` refuses a normal chain that leaves out the root

- **Severity / confidence:** Low, Confirmed on Linux. On Windows, Schannel failed these ML-DSA handshakes with exit 35.
- Server: `curlreview/nginx-mldsa:1`, which sends leaf and intermediate.
- Repro: `curl --cacert root-mldsa.pem --mldsa-verify https://localhost:P/`.
- Expected: accepted. RFC 8446 4.4.2 lets a server omit the root, and ADR-1126 itself says the server "sends its intermediates".
- Actual: exit 60, `the issuer of certificate 1 is not in the server's chain`. The option passes an all-ML-DSA chain only if the server also sends its root.
- Source: `MlDsaCertificateCheckHook.cs`.
- Acceptance: the repro exits 0; with a wrong `--cacert` it exits 60.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-254's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-23 (session lane 2, commit 600ac2cd86, ADR-1782). Reproduced first with the Linux build of before the change, against OpenSSL 3.5.5 `s_server` with
  an all-ML-DSA chain (leaf and intermediate sent). Cause: the hook looked for an issuer only among the certificates sent. It now looks up a
  self-issued certificate of that name among those the transfer trusts and verifies the signature with its key.
- Linux binary after the change: `--cacert root.crt --mldsa-verify` exit 0 (was 60); a wrong `--cacert` 60; no `--cacert` 60; `-k` 60, as before;
  a chain with the root sent 0, as before.
- Still refused, by decision: a server that leaves its intermediate out, even when `--cacert` holds it (ADR-1782).
- On Windows, Schannel fails an ML-DSA handshake with exit 35 before the option is asked; that was not changed or run again.
- Checks: solution build 0 warnings; 66178 fast tests passed; one NATS conformance test failed, from BL-7132, and passes since the rebase onto
  `18f945f05e`. `Curl.Extension.MlDsaCertificates` has no member outside the gates; every new Networking member is inside.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: fbaaf2d7 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51298191849 passed on Windows, Linux and quality; macOS tests are skipped
