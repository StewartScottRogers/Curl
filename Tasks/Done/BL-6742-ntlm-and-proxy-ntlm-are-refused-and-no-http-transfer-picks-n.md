---
id: BL-6742
title: --ntlm and --proxy-ntlm are refused and no HTTP transfer picks NTLM, as curl 8.24.0 dropped it
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6741]
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptionTable.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptions.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlAiHelpText.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.ProxyTlsAndAuthentication.cs, CommandLine/Cli/Curl.Cli.UnitTests, Security/Authentication/Curl.Authentication.UnitLibrary/HttpAuthSchemeRanking.cs, Security/Authentication/Curl.Authentication.UnitLibrary/RankedHttpAuthenticator.cs, Security/Authentication/Curl.Authentication.UnitLibrary/HttpChallengeSchemes.cs, Security/Authentication/Curl.Authentication.UnitTests, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/HttpAuthSchemes.cs, Original/Protocols/Http, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary/WsAuthUsingLines.cs, Transfer/Engine, Transfer/Networking/Curl.Networking.UnitLibrary/ConnectTunnelVerboseLines.cs, Hosts, Conformance/Harness, Conformance/LibTest]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6742 — --ntlm and --proxy-ntlm are refused and no HTTP transfer picks NTLM, as curl 8.24.0 dropped it


## Goal

With `CURL_EXTENSIONS=0`, Curl treats HTTP and proxy NTLM exactly as curl 8.24.0 does: it has none.

## Context

ADR-1641 decision 2. curl 8.24.0 removed NTLM but kept the options. From its source:

- `src/tool_getparam.c`: `--ntlm` is refused when the feature is missing, and `--no-ntlm` is accepted.
  `--proxy-ntlm` is refused, and so is `--no-proxy-ntlm`, because that case does not look at the
  toggle. The refusal is `PARAM_LIBCURL_DOESNT_SUPPORT`: exit 2 and
  `curl: option --ntlm: the installed libcurl version does not support this`, which
  `CommandLineRefusal` already words. `--ntlm-wb` stays a deprecated option with no function.
- `lib/setopt.c`: `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` drop the `CURLAUTH_NTLM` bit, and return
  `CURLE_NOT_BUILT_IN` (4) when no other scheme is left.
- `lib/version.c`: `curl -V` and `curl_version_info` do not list `NTLM`.
- `--anyauth` and `--proxy-anyauth` never pick NTLM. `--negotiate` already never uses it (ADR-1276).

Keep the hand-built code (`Curl.Ntlm`, `NtlmHttpAuthenticator`, the HTTP handler's NTLM exchange):
BL-6744 brings the two options back as an extension and SMB uses `Curl.Ntlm`. Put the choice behind
one seam that BL-6744 can turn on, off by default, rather than deleting the exchange.

## Acceptance criteria

- [x] `--ntlm`, `--proxy-ntlm` and `--no-proxy-ntlm` each exit 2 with the message quoted in Context; `--no-ntlm` and `--ntlm-wb` are accepted. Each is pinned in `Curl.Cli.UnitTests`.
- [x] `--anyauth` against a `401` offering only `NTLM` sends no NTLM answer, pinned in a unit test; the same for `--proxy-anyauth` and a `407`.
- [x] `curl -V` lists no `NTLM` on any platform, and neither does libcurl's version information.
- [x] In `Libcurl`, `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` set to `CURLAUTH_NTLM` alone return `CURLE_NOT_BUILT_IN`, and set with `CURLAUTH_BASIC` too return `CURLE_OK`.
- [x] `--ai-help` says the two options are refused with exit 2.
- [x] Cases that leave `PassingUpstreamCases.txt` are only ones that need NTLM, listed in Notes.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Design (ADR-1642, decided by Claude under Stewart's delegation): one switch per layer, all off by default, which BL-6744 turns on together; nothing of the NTLM exchange is deleted.

- Command line: `CommandLineOptions.ActsAsNtlmBuild` (parser parameter `actsAsNtlmBuild`, runner/composition parameter `parsesAsNtlmBuild`), `CommandLineOption.RefusedWithoutNtlm(alsoWhenTurnedOff)`: `--ntlm` refused, `--no-ntlm` accepted; `--proxy-ntlm` and `--no-proxy-ntlm` both refused. `--ntlm-wb` unchanged (accepted, no function).
- `--anyauth`/`--proxy-anyauth`: `EasyOptionsFromCommandLine.MethodsOf` and `ProxyAuthSchemesOf` drop the NTLM bit; `HttpRequestOptionsMapping` reads "every method but NTLM" as anyauth. Pinned end to end in `CurlCompositionNtlmTests` (401 offering only NTLM, 407 offering only NTLM) with NTLM off.
- Libcurl: `EasyAuthenticationOptionSetters.NtlmIsBuiltIn` (internal static, false, like `SrpIsBuiltIn`); NTLM bit dropped from CURLOPT_HTTPAUTH/PROXYAUTH, NOT_BUILT_IN when nothing else is left. Libcurl.csproj gained InternalsVisibleTo for Curl.Console.UnitTests and Curl.Conformance.LibTest.UnitTests so their tests (`[DoNotParallelize]`) can turn it on. The curl tool applies its options through these setters, so BL-6744 must set `NtlmIsBuiltIn` (and pass `parsesAsNtlmBuild`) when the extension is on.
- `-V`: `NTLM` removed from `CurlVersionText` (both lines) and `ManagedCurlVersion` (which feeds Libcurl's `curl_version_info`); also from the harness's reported features (`UpstreamCurlVersionLineFeatures`).
- `--ai-help`: `--ntlm` and `--proxy-ntlm` sections carry the refusal line (`CurlAiHelpText.NoNtlmRefusalLine`, pinned in `NtlmRefusalTests`).
- Not changed: `Curl.Api` users setting `HttpAuthenticationMethods.Ntlm` directly on `EasyAuthenticationOptions` still get NTLM (only the libcurl setopt face drops it); mail and LDAP NTLM (BL-6743).
- Cases removed from `PassingUpstreamCases.txt` (53, all skipped now for "Curl lacks the feature NTLM"): 67 68 69 70 76 81 89 90 91 150 155 159 162 169 170 176 209 213 239 243 265 267 547 548 555 590 694 775 776 822 827 831 834 868 873 877 880 906 921 933 936 1008 1021 1097 1100 1215 1600 2025 2028 2029 2030 2031 2032.
- Tests: existing NTLM tests now parse as an NTLM build (`NtlmBuildParser` in Cli.UnitTests, `NtlmBuildCommandLine` in Engine.UnitTests, `parsesAsNtlmBuild` in Console tests, Libcurl tests flip `NtlmIsBuiltIn`); new: `NtlmRefusalTests`, Libcurl setter test, Console anyauth/proxy-anyauth/refusal tests, Engine tunnel test.
- Quality: `Measure-CodeQuality.ps1 -Library Curl.Cli.UnitLibrary,Curl.Console,Libcurl,Curl.Engine.UnitLibrary`: 100% line and branch; `TryMethods` was complexity 14 and was split (`MethodsCode`).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 55fb9566 d0a29f58 65635533 2c10b569 54e9a7c3 cbfddf54 44447f62.
- 2026-12-16: Done. Seams per ADR-1642; 53 NTLM-only upstream cases left the ratchet; Measure-CodeQuality on Curl.Cli.UnitLibrary, Curl.Console, Libcurl and Curl.Engine.UnitLibrary is 100% line and branch with no failing member.
- 2026-12-16: Doing -> Done. NTLM refused and never picked; seams per ADR-1642
