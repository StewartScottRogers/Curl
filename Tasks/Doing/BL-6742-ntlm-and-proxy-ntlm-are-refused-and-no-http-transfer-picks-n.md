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
completed:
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

- [ ] `--ntlm`, `--proxy-ntlm` and `--no-proxy-ntlm` each exit 2 with the message quoted in Context; `--no-ntlm` and `--ntlm-wb` are accepted. Each is pinned in `Curl.Cli.UnitTests`.
- [ ] `--anyauth` against a `401` offering only `NTLM` sends no NTLM answer, pinned in a unit test; the same for `--proxy-anyauth` and a `407`.
- [ ] `curl -V` lists no `NTLM` on any platform, and neither does libcurl's version information.
- [ ] In `Libcurl`, `CURLOPT_HTTPAUTH` and `CURLOPT_PROXYAUTH` set to `CURLAUTH_NTLM` alone return `CURLE_NOT_BUILT_IN`, and set with `CURLAUTH_BASIC` too return `CURLE_OK`.
- [ ] `--ai-help` says the two options are refused with exit 2.
- [ ] Cases that leave `PassingUpstreamCases.txt` are only ones that need NTLM, listed in Notes.
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 55fb9566 d0a29f58 65635533 2c10b569 54e9a7c3 cbfddf54 44447f62.
