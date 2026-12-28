---
id: BL-7042
title: Fix fitness finding STD-552: Linux Kerberos GSS failure texts lack the minor message
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Security/Authentication/Curl.Authentication.UnitLibrary/HandBuiltKerberosSecurityContext.cs, Security/Authentication/Curl.Authentication.UnitLibrary/NegotiateFailureLines.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-28
---
# BL-7042 — Fix fitness finding STD-552: Linux Kerberos GSS failure texts lack the minor message

## Goal

Finding STD-552 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-552: Linux: GSS failure texts lack or change the minor message

- **Severity:** Low. **Confidence:** Confirmed against `curlimages/curl` 8.24.0 (the `Negotiate aGVs…` and `oQcwBaADCgEA`/`EB` rows repeat across the origin and proxy modes; the credential-cache and `krb5.conf` rows ran once). **Area:** Kerberos `-v` text. **Platform:** Linux.
- **Repro:** `curl -v -sS --negotiate -u : http://web.test.local/…`:

| Condition | `curlimages/curl` 8.24.0 | Port |
|---|---|---|
| Server token `Negotiate aGVsbG8gd29ybGQ=` | `Invalid token was supplied. Unknown error.` | `Invalid token was supplied.` |
| Server token `Negotiate oQcwBaADCgEA` or `oQcwBaADCgEB` | `… SPNEGO acceptor did not return a valid token.` | `Invalid token was supplied.` |
| `KRB5CCNAME` names a file that is not a cache | `gss_acquire_cred() failed: … Unsupported credentials cache format version number (filename: …).` | `gss_init_sec_context() failed: … SPNEGO cannot find mechanisms to negotiate.` |
| `KRB5CCNAME=MEMORY:` | `gss_acquire_cred() failed: … No Kerberos credentials available (default cache: MEMORY:).` | same as the row above |
| No `krb5.conf` | `Cannot find KDC for realm "TEST.LOCAL".` | `Unspecified GSS failure.  Minor code may provide more information.` |

- **Likely source:** the GSS message text in `Curl.Kerberos.UnitLibrary`.
- **Acceptance check:** the lines equal `curlimages/curl` 8.24.0's.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

The review of 2026-12-23T0615, run against `23b14fca0e` (`v0.4.0-preview.30`), found it again. Its newer wording, verbatim, wins where the two differ:

### Newer wording: STD-552 [Low] (PARTLY FIXED): Wrong Negotiate error text for unusable credential caches

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed. Negotiate. Linux.**
- **Set-up:** any server that answers 401 with `WWW-Authenticate: Negotiate`.
- **Repro:** `KRB5CCNAME=/etc/hostname curl -q -v --negotiate -u : http://localhost:P/`; also `KRB5CCNAME=MEMORY:` and `KCM:`
- **Expected:** `gss_acquire_cred() failed: ... No Kerberos credentials available: Unsupported credentials cache format version number (filename: ...)`; `(default cache: MEMORY:)`; `No KCM server found`.
- **Actual:** `gss_init_sec_context() failed: ... SPNEGO cannot find mechanisms to negotiate.`
- **Source:** the Kerberos credential-cache code in `Security/Authentication`.
- **Acceptance:** texts equal.

The review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against `0de3079344`, found it again. Its newer wording, verbatim, wins where the two differ:

### STD-552 [Low] (NOT FIXED): Negotiate error text for unusable credential caches

- Confidence: Confirmed
- Protocol/area: Negotiate, Linux
- Repro: server answering 401 `WWW-Authenticate: Negotiate`; `KRB5CCNAME=/etc/hostname curl -v --negotiate -u : http://localhost:P/`; also `KRB5CCNAME=MEMORY:` and `KCM:`
- Expected (8.24.0): `gss_acquire_cred() failed: ... No Kerberos credentials available: Bad format in credentials cache (filename: /etc/hostname)`; `(default cache: MEMORY:)`; `No KCM server found`
- Actual: `gss_init_sec_context() failed: ... SPNEGO cannot find mechanisms to negotiate.` in all three.
- Likely location: Kerberos credential-cache code in Security/Authentication.
- Acceptance check: texts equal.

## Acceptance criteria

- [x] STD-552's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- 2026-12-28, session lane 2: fixed, ADR-2017. 18 caches against curl 8.24.0 on Linux: -v lines identical. Windows uses SSPI, no cache file. Gates pass.


## Log

- 2026-12-21: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: d2c75116 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52251581559 passed
