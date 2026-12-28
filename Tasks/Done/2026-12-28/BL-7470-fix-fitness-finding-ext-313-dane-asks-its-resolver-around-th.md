---
id: BL-7470
title: Fix fitness finding EXT-313: --dane asks its resolver around the proxy given with -x
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/Dane/Curl.Extension.Dane.UnitLibrary, Extended/Features/Dane/Curl.Extension.Dane.UnitTests, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Certificates, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection/EndpointProxySelector.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Certificates/CertificateCheckTunnelTests.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitTests/Connection/EndpointProxySelectionTests.cs, Hosts/Curl/Curl.Console/CurlComposition.cs, Hosts/Curl/Curl.Console.UnitTests/ExtensionCertificateCheckProxyTests.cs, Hosts/Api/Curl.Api/Composition/ExtensionHookActivation.cs, Documentation/Planning/Decisions/ADR-2004-a-download-verifier-judges-the-whole-file-and-dane-asks-its-resolver-through-the-proxy.md]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7470 — Fix fitness finding EXT-313: --dane asks its resolver around the proxy given with -x

## Goal

EXT-313 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-313 [Medium] (new): `--dane` asks its resolver directly, around the proxy given with `-x`

- Confidence: Confirmed for the direct connection (Linux, twice: SOCKS5h and CONNECT); the server name being in the later TLSA query is by design of the lookup
- Protocol/area: `--dane` with `-x`, `-p`, proxy variables
- Repro: UDP DNS logger on 27053, a logging SOCKS5/CONNECT proxy on 27010, an HTTPS server on 27003 (certificate from ca.pem):
  `curl --cacert ca.pem --dane 127.0.0.1:27053 -x socks5h://127.0.0.1:27010 https://localhost:27003/x`
  and the same with `-p -x http://127.0.0.1:27010`.
- Expected: the DNSSEC queries go through the proxy (as `--dns-over-tls` and `--dns-over-quic` now do, ADR-1716; ADR-1546 calls a direct connection despite a requested proxy a security defect), or the combination is refused, or at least the help says the lookup is direct.
- Actual: the DNS logger receives `DNSKEY .` by UDP straight from the client; the proxy log shows only the connection to the target (`SOCKS localhost 27003` / `CONNECT localhost:27003`). With socks5h the user asked for no local resolution, yet the resolver sees the client's address and the lookups for the target name (`_443._tcp.<host>`). (Exit 60 in this repro only because the mock zone is unsigned.) The help covers `--ssh-jump`, `--wireguard` and `--masque`, not `-x`.
- Likely location: `Curl.Extension.Dane.UnitLibrary/Lookup/DnssecQueryTransport.cs` (no proxy selector).
- Acceptance check: the proxy log shows a connection to the resolver and the resolver sees no packet from the client directly; or exit 2/7 naming the proxy.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-313's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Done in b08abdcc10, session lane 6, 2026-12-27; ADR-2004. The repro still sent `DNSKEY .` by UDP straight from the client, with every kind of proxy.
- The lookups go through the proxy selected for `https://<resolver>:<port>/`, over TCP, and never by UDP. A proxy that fails or refuses the
  port ends the transfer with exit 60 and a message that names the proxy; nothing is asked directly instead.
- Run on Windows with SOCKS4, 4a, 5 and 5h, CONNECT with and without `-p`, `https_proxy`, `ALL_PROXY`, `imaps_proxy`, `--preproxy` alone and with
  an HTTP proxy, and for the check of a `--doh-url` server: the proxy log shows the connection to the resolver, which sees no datagram.
  On Linux with 4a, 5h, CONNECT and `https_proxy`. `--noproxy` for the resolver asks it directly.
- `--ssh-jump`, `--wireguard` and `--masque` come first, as ADR-1828 has it (unit tests; not run end to end).
- The mock zone is unsigned, so each run ends in exit 60 as the review's did; the unit tests cover signed answers over TCP.
- The first check on GitHub found `DaneCheckHook.RefusalOfAsync` over the complexity limit; it was split and the second check passed whole.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: acf30b74 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52189157662 passed
