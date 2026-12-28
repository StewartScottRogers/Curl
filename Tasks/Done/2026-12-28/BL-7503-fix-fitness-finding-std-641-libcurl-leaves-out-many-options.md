---
id: BL-7503
title: Fix fitness finding STD-641: --libcurl leaves out many options
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7503 — Fix fitness finding STD-641: --libcurl leaves out many options

## Goal

STD-641 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### STD-641 [Low] (new): `--libcurl` leaves out many options, and writes port-only scheme names into CURLOPT_PROTOCOLS_STR

- Confidence: Confirmed
- Protocol/area: --libcurl, Linux (missing lines) and Windows
- Repro: `curl -s -o o --libcurl - <option> U/x` for each option below, diffed against refcurl; and `curl -s -o o --libcurl - --proto -ftp U/x | grep PROTOCOLS_STR`
- Expected (refcurl): `--cert-status` CURLOPT_SSL_VERIFYSTATUS; `--compressed-ssh` SSH_COMPRESSION; `--curves x` SSL_EC_CURVES; `--doh-cert-status` DOH_SSL_VERIFYSTATUS; `--engine x` SSLENGINE; `--hostpubsha256` SSH_HOST_PUBLIC_KEY_SHA256; `--hostpubmd5` SSH_HOST_PUBLIC_KEY_MD5; `--http2` and `--http2-prior-knowledge` HTTP_VERSION; `--key k` SSH_PRIVATE_KEYFILE; `--pubkey k` SSH_PUBLIC_KEYFILE; `--tls13-ciphers` TLS13_CIPHERS; `--proxy-tls13-ciphers` PROXY_TLS13_CIPHERS. PROTOCOLS_STR lists only libcurl protocols.
- Actual: none of those lines is generated (the generated program silently behaves differently: no SSH key, no HTTP/2 choice, no TLS 1.3 cipher limit). PROTOCOLS_STR starts `abfs,abfss,amqp,amqp1,...`, which real libcurl does not know (the generated setopt would fail: Probable).
- Likely location: the --libcurl source builder (ADR-0306, "built from the transfers performed"); Curl.Console / Curl.Cli (not traced).
- Acceptance check: the diff against refcurl is empty for each option.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-641's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Compared 263 command lines with curl 8.24.0 (official Windows build; curlimages 8.24.0, which has libssh2 and HTTP/2) on 2026-12-27.
- Fixed: off Windows the SSL_EC_CURVES, SSL_SIGNATURE_ALGORITHMS, SSL_VERIFYSTATUS, DOH_SSL_VERIFYSTATUS, TLS13_CIPHERS, PROXY_TLS13_CIPHERS and SSLENGINE lines; HTTP_VERSION for --http2 and --http3; the --mptcp line's place; PROTOCOLS_STR lists libcurl schemes only; a known_hosts file found beside a host key hash is written; `--libcurl <file>` with no URL writes the file (BL-7519's third bullet, done here: tick it there).
- On Windows the TLS-backend lines stay out, as the Schannel build writes none (platform rule). The SSH lines STD-641 names matched already.
- Left, outside STD-641: --httpsig-* without a key id (curl writes four setopt lines, Curl none); --skip-existing that skips (Curl adds the cannot-be-generated comment); --proto-redir -ftp starts from every protocol (filed as its own task).

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: ae94141f 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52256631712 passed
