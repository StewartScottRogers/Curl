---
id: BL-7151
title: Fix fitness finding STD-594: `--aws-sigv4` for S3 signs the wrong path when it holds `= ( ) + : ' @ , ; & $ !`
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/AwsSigV4UriEncoding.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7151 — Fix fitness finding STD-594: `--aws-sigv4` for S3 signs the wrong path when it holds `= ( ) + : ' @ , ; & $ !`

## Goal

Finding STD-594 from the outside fitness review of 2026-12-23T0615 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-594 [High] (new): `--aws-sigv4` for S3 signs the wrong path when it holds `= ( ) + : ' @ , ; & $ !`

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **High, Confirmed. Authentication, sigv4. Windows, Linux.**
- **Set-up:** MinIO RELEASE.2026-08-04, user `a2user`, password `a2secret99`, bucket `bkt`.
- **Repro:** `curl -q -sS -g --aws-sigv4 aws:amz:us-east-1:s3 -u a2user:a2secret99 -X PUT --data-binary hi "http://127.0.0.1:P/bkt/dt=2026-01-01/f.csv"`
- **Expected:** 200 (`off` 8.24.0). In `ci` and `byo`, the signature covers the path with those bytes percent-encoded.
- **Actual:** 403 `SignatureDoesNotMatch`, for PUT and GET. The keys `report(1).pdf`, `a+b`, `a:b`, `it's`, `x@y`, `a,b;c` and `a&b$c!` fail the same way. `plain.txt` and `x%20y` work.
- **Note:** `sys` 8.23.0 fails identically; 8.24.0 fixed it ("http_aws_sigv4: encode non-unreserved path characters [339]"). The port lists that fix as covered by test2418, but only non-S3 services encode.
- **Source:** `AwsSigV4UriEncoding.CanonicalPath` (`Security/Authentication/Curl.Authentication.UnitLibrary`), whose S3 branch returns the path unchanged.
- **Acceptance:** 200 for every key above, with existing `%XX` sequences not encoded twice.
- **Second check by the orchestrator:** reproduced on Windows against MinIO for three of the names, PUT and GET; official curl 8.24.0 stores all of them.

## Acceptance criteria

- [x] STD-594's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Commit edff4e7851. Cause: the S3 branch of `AwsSigV4UriEncoding.CanonicalPath` returned the path unchanged. It now encodes all but unreserved bytes and `/`, keeping existing `%XX`; the unit1979 port now has curl 8.24.0's rows. Signatures match curl 8.24.0 recordings, and the built curl stored and fetched all ten keys on a local MinIO. Real AWS not tried.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 82956d35 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51432050511 passed
