---
id: BL-7491
title: Fix fitness finding EXT-334: --mldsa-verify refuses a chain with an extra or out-of-order certificate
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/MlDsaCertificates/Curl.Extension.MlDsaCertificates.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7491 — Fix fitness finding EXT-334: --mldsa-verify refuses a chain with an extra or out-of-order certificate

## Goal

EXT-334 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-334 [Low] (new): `--mldsa-verify` refuses a valid chain that holds an extra or out-of-order certificate

- Confidence: Confirmed (Linux, twice)
- Protocol/area: `--mldsa-verify`
- Repro: ML-DSA-65 root, intermediate and localhost leaf, plus a second unrelated self-signed certificate. `openssl s_server -accept 27404 -cert leaf.pem -key leaf.key -cert_chain extra-then-int.pem -www`, so the server sends leaf, unrelated, intermediate. `curl --cacert root.pem --mldsa-verify https://localhost:27404/`
- Expected: 200, as without the option. RFC 8446 section 4.4.2: implementations SHOULD handle extraneous certificates and any order after the end-entity certificate.
- Actual: `curl: (60) --mldsa-verify: certificate 0's issuer name is not the subject of the certificate after it`. Without `--mldsa-verify`: 200. The same happens when the server's chain repeats the leaf.
- Likely location: `Extended/Features/MlDsaCertificates` chain check (takes the next certificate as the issuer).
- Acceptance check: the repro returns 200; with a different root in `--cacert` it still exits 60.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-334's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Lane 2: MlDsaPathCheck finds issuers by name. An issuer out of date is now refused, also under -k (ADR-2012). The finding's repro was run on Linux (.NET 10 Alpine image, OpenSSL 3.5.10 s_server): extra-then-intermediate and repeated-leaf chains give 200, another root in --cacert exit 60.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 52efbaf0 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
