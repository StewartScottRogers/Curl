---
id: BL-7202
title: Fix fitness findings STD-598, STD-599: Ed25519 PKCS#12 client certificates and host names .NET calls invalid
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/ClientCertificateLoader.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltCertificateVerifier.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-28
---
# BL-7202 — Fix fitness findings STD-598, STD-599: Ed25519 PKCS#12 client certificates and host names .NET calls invalid

## Goal

Findings STD-598, STD-599 from the outside fitness review of 2026-12-23T0615 no longer reproduce: Curl behaves as their acceptance checks state. They are one task because they are small and in the same area.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch: many fixes landed after the reviewed commit. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The findings, verbatim:

### STD-598 [Low] (new): Ed25519 client certificate in PKCS#12 is refused

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed (repeated). Client certificates. Linux.**
- **Repro:** `curl -q -sS --cacert root.pem --cert clied.p12:secret --cert-type P12 https://localhost:P/` against `openssl s_server -Verify 5 -CAfile root.pem -cert leaf.pem -key leaf.key -www`
- **Expected:** 200.
- **Actual:** exit 58, `could not parse PKCS12 file, check password ... mac verify failure`. The password is right. The same key as PEM works, and so does an RSA P12.
- **Source:** PKCS#12 loading for `--cert`; class not located.
- **Acceptance:** 200.

### STD-599 [Low] (new): Host names that .NET calls invalid fail on TLS

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed (2 runs). Name check. Linux.**
- **Set-up:** server certificate with SAN `*.ex.test`.
- **Repro:** `curl -q -sS -v --cacert root.pem --resolve _x.ex.test:P:127.0.0.1 https://_x.ex.test:P/`
- **Expected:** 200.
- **Actual:** exit 35, `The provided value is not a valid DNS hostname or IP Address. (Parameter 'hostname')`. The same with `--cert`, and with `-k -v`. A 64-character label fails on both routes. `my_service.ex.test` works.
- **Source:** `HandBuiltCertificateVerifier.MatchesAsCurlDoes`, which calls `MatchesHostname`.
- **Acceptance:** 200 on both routes.

The review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against `0de3079344`, found it again. Its newer wording, verbatim, wins where the two differ:

### STD-599 [Low] (NOT FIXED): Host names .NET calls invalid fail on TLS

- Confidence: Confirmed
- Protocol/area: TLS name check, Linux
- Repro: certificate with SAN `*.ex.test`; `curl -sS --cacert root.pem --resolve _x.ex.test:P:127.0.0.1 https://_x.ex.test:P/`; also a 64-character first label.
- Expected: 200.
- Actual: exit 35, `TLS connect error: The provided value is not a valid DNS hostname or IP Address. (Parameter 'hostname')`
- Likely location: HandBuiltCertificateVerifier.MatchesAsCurlDoes (calls .NET MatchesHostname).
- Acceptance check: 200 for both names.

## Acceptance criteria

- [x] STD-598's acceptance check holds on the platforms it names.
- [x] STD-599's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-24, session lane 4: STD-598 is fixed by BL-7257 (`bbb47937e7`, ADR-1891), with tests in `Pkcs12HandBuiltKeyTests`. Measured on Linux with TLS 1.2 and 1.3: Ed25519 and Ed448 PKCS#12 files give exit 0, as curl 8.24.0 does. STD-599 is still open.
- 2026-12-28, session lane 2: STD-599 fixed (only an IP literal goes to MatchesHostname). Measured against curl 8.24.0: Linux, 27 cases identical; Windows, _x, a 64-character label, .ex.test and a.b.ex.test identical. Gates pass.


## Log

- 2026-12-23: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: e013d397 d021da9a be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52251581559 passed
