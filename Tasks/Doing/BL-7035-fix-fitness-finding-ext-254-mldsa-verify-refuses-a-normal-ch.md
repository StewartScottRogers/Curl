---
id: BL-7035
title: Fix fitness finding EXT-254: `--mldsa-verify` refuses a normal chain that leaves out the root
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/MlDsaCertificates/Curl.Extension.MlDsaCertificates.UnitLibrary/MlDsaCertificateCheckHook.cs]
requirement: none
created: 2026-12-21
completed:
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

- [ ] EXT-254's acceptance check holds on the platforms it names.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [ ] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: fbaaf2d7 be179a8f 06ae493a c271975f efc6e1b7.
