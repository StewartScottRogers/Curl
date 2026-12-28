---
id: BL-7493
title: Fix fitness findings STD-495, STD-497, STD-550, STD-551, STD-564: re-check the TLS text and -v findings fixed after the reviewed build
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary, CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7493 — Fix fitness findings STD-495, STD-497, STD-550, STD-551, STD-564: re-check the TLS text and -v findings fixed after the reviewed build

## Goal

STD-495, STD-497, STD-550, STD-551, STD-564 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

BL-7040, BL-7041, BL-7047, BL-7442 and BL-7454 changed this code after the reviewed build. Run each repro on the current branch, record the result in the Notes and fix only what is left.

The findings, verbatim:

### STD-495 [Low] (PARTLY FIXED): Schannel WARNING line missing with --ciphers

- Confidence: Confirmed
- Protocol/area: TLS verbose text, Windows
- Repro: any HTTPS server on P: `curl -v -k --ciphers bogus https://127.0.0.1:P/`
- Expected (C:\Windows\System32\curl.exe 8.23.0): `* schannel: WARNING: This version of Schannel negotiates a less-secure TLS version than TLS 1.3 because the user set an algorithm cipher list.` before `* schannel: Failed setting algorithm cipher list`; exit 59.
- Actual: only the second line; exit 59.
- Likely location: Schannel-style verbose writer.
- Acceptance check: both lines appear.

### STD-497 [Low] (PARTLY FIXED): Two TLS alert error texts still differ

- Confidence: Confirmed
- Protocol/area: TLS errors, Linux
- Repro: TCP listener that reads the ClientHello then sends raw bytes and half-closes: (a) `15 03 03 00 03 02 28 00` (b) `15 03 03 00 02 01 5a` repeated 20 times. `curl -sS -m 5 -k https://127.0.0.1:P/`
- Expected (8.24.0): exit 35, (a) `error:0A0000CD:SSL routines::invalid alert` (b) `error:0A000199:SSL routines::too many warn alerts`
- Actual: exit 35, (a) `error:0A00009F:SSL routines::length mismatch` (b) `error:0A000442:SSL routines::tlsv1 alert user cancelled`
- Likely location: OpenSSL error mapping in the port's TLS client.
- Acceptance check: texts equal.

### STD-550 [Low] (NOT FIXED): --http1.0 over TLS offers only http/1.1 in ALPN

- Confidence: Confirmed
- Protocol/area: TLS ALPN, Windows and Linux
- Repro: `curl -v -sS -k --http1.0 https://127.0.0.1:P/`
- Expected: `* ALPN: curl offers http/1.0,http/1.1` (8.24.0; Windows 8.23.0 too)
- Actual: `* ALPN: curl offers http/1.1`
- Likely location: ALPN list passed to the TLS providers.
- Acceptance check: the expected line appears.

### STD-551 [Low] (PARTLY FIXED): Path length exceeded with a partial chain gives verify result 20

- Confidence: Confirmed
- Protocol/area: certificate verification, Linux
- Repro: root -> intermediate "A" (pathlen:0) -> intermediate "B" -> leaf for localhost; server sends leaf, B, A. `curl -sS --cacert A.crt -w "[%{exitcode} %{ssl_verify_result}]" https://localhost:P/`
- Expected: `[60 25]`, `path length constraint exceeded`
- Actual: `[60 20]`, `unable to get local issuer certificate`. Separately, an origin refused through an HTTPS-proxy tunnel (--proxy-cacert only) still gives the port `[60 20]` where 8.24.0 gives exit 35 (the port's answer is the more useful one).
- Likely location: certificate verifier check order.
- Acceptance check: `[60 25]`.

### STD-564 [Low] (PARTLY FIXED): `-v`/trace and `--libcurl` differences

- Confidence: Confirmed
- Protocol/area: -vv, --trace-config, --libcurl; Windows and Linux
- Repro: `curl -vv -s -o o U/x 2>&1 | grep SETUP` ; `curl -s -o o -z 2020-01-01 --libcurl - U/x` ; `curl -s -o o --hsts h -L -u a:b -k --libcurl - U/x` ; `curl -s -o o --trace-config dns -v U/x`
- Expected (refcurl): `[SETUP] happy eyeballing`, `query ALPN`, `using HTTP/1.x`, `removing connected setup filter`, `destroy`; CURLOPT_TIMEVALUE_LARGE and CURLOPT_SSH_KNOWNHOSTS lines; CURLOPT_HSTS earlier; DNS lines carry `[A+AAAA]`, `cache lookup ...`.
- Actual: an extra `[SETUP] added`, no `query ALPN` / `using HTTP/1.x`; both libcurl lines missing; HSTS later; `--trace-config dns/network/multi/read,write` and `-vvv` component lines differ.
- Fixed since last report: gzip-ended line and num_connects, CONNECT NUL head, "Ignore 4 bytes", "Carriage return found", netrc line, Linux refused "from" address.
- Likely location: info-line classes in Transfer/Engine; the --libcurl builder.
- Acceptance check: the listed lines equal refcurl.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-495's acceptance check holds on the platforms it names.
- [x] STD-497's acceptance check holds on the platforms it names.
- [x] STD-550's acceptance check holds on the platforms it names.
- [x] STD-551's acceptance check holds on the platforms it names.
- [x] STD-564's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Session lane 5, 2026-12-27. Every repro run again; all five were already fixed, so no code changed.
- STD-495 fixed: both lines, same as System32 curl 8.23.0 (`SchannelTrustTextTests`).
- STD-497 fixed: both alert texts equal 8.24.0 on Linux (`HandBuiltTlsProviderTests.FitnessStd497`).
- STD-550 fixed: `http/1.0,http/1.1` on Windows and Linux (`HttpVersionMappingTests`).
- STD-551 fixed: `[60 25]` on Linux (`OpenSslVerifyResultTests`, `FitnessStd551Tests`).
- STD-564 fixed for the listed lines: SETUP, TIMEVALUE_LARGE, SSH_KNOWNHOSTS, HSTS place, DNS
  (`CurlCommandRunnerHttpsConnectTraceTests`, `LibcurlSourceCodeTransferFileTests`). `-vvv` and `--trace-config`
  component lines still differ from 8.24.0: filed as follow-ups beside BL-7366.

- 2026-12-28, coordinating session: the last four criteria are ticked because no code or test changed; the tests named above already pin all five findings. The build and fast tests passed in CI run 52245980753.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: b4f16f79 d5ef40a4 c20b0d08 c777b69e 4a0ef8da 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. All five findings were already fixed; no code changed. CI run 52245980753 passed.
