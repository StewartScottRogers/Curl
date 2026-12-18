---
id: BL-6744
title: --ntlm and --proxy-ntlm work again as the option extension Curl.Extension.Ntlm
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6742]
touches: [Extended/Features/Ntlm, Extended/Composition/Curl.Extension.Composition.UnitLibrary, Extended/Abstractions, CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/CurlAiHelpText.cs, CommandLine/Cli/Curl.Cli.UnitTests, Transfer/Engine, Hosts, Curl.slnx, README.md]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6744 — --ntlm and --proxy-ntlm work again as the option extension Curl.Extension.Ntlm


## Goal

An explicit `--ntlm` or `--proxy-ntlm` works by default, as an extension, while `CURL_EXTENSIONS=0`
answers as curl 8.24.0 does.

## Context

ADR-1641 decision 2, under the extension rules of ADR-0999 (root `CLAUDE.md`, "Extensions"). It does
for NTLM what BL-6190 did for SMB: scripts that use the option keep working.

`Curl.Extension.Ntlm` lives in `Extended/Features/Ntlm/`, with one line in `Curl.slnx` and one in the
composition's catalogue. It differs from the other option extensions in one way: curl knows the
names and refuses them, so the parser must ask the extension before it gives BL-6742's refusal. The
extension turns on the seam BL-6742 left. It may not reference a `Curl.Original.Protocol.*` library
(`VerifyExtensionIsolation`).

It covers only the two options and their `--no-` forms:

- `--anyauth` and `--proxy-anyauth` still never pick NTLM.
- `curl -V` does not list it, and `Libcurl` does not have it.
- `Curl.Api` and `Curl.Mcp` follow `CURL_EXTENSIONS` as they do for every extension.

It is tested against MS-NLMP and the behaviour recorded in ADR-0181 and ADR-0270, not against curl.

## Acceptance criteria

- [x] By default `--ntlm -u u:p` sends Type 1, then Type 3 on the same connection (ADR-0181), and `--proxy-ntlm` does so for a `407` (ADR-0270); pinned in unit tests.
- [x] With `CURL_EXTENSIONS=0` all of BL-6742's refusal tests pass.
- [x] `--anyauth` picks no NTLM and `curl -V` lists no `NTLM`, with extensions on or off.
- [x] `--ai-help` and the root `README.md` describe the two options as an extension.
- [x] The new library is within all four quality gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Design (ADR-1644, decided by Claude under Stewart's delegation): `Curl.Extension.Ntlm` (Extended/Features/Ntlm) registers its description in `ExtensionDescriptionCatalogue` and one line in `Curl.slnx`; it adds no `ExtensionOption` (curl's names). `ExtensionSwitch.AreOn` reads `CURL_EXTENSIONS`; `parsesAsNtlmBuild` is now `bool?` and null follows it, so by default the command line is read as an NTLM build and `CURL_EXTENSIONS=0` gives BL-6742's refusals.
- Per-handle, no global: `CurlEasy.SetOptionAsNtlmBuild` -> `EasyOptionDispatch.SetOptionAsNtlmBuild` -> `EasyAuthenticationOptionSetters.TrySetMethodsOnNtlmBuild`; `ToolEasyHandle.SetOptions(setopts, ntlmIsBuiltIn)` passes it. Libcurl's public face and the static default are untouched (Libcurl has no NTLM). `Libcurl.csproj` gained InternalsVisibleTo `curl`.
- `--anyauth` and `--proxy-anyauth` never pick NTLM with the extension on either (`EveryAuthSchemeRequested` made public; `ProxyKeepsNtlm`). Tests updated: EasyOptionsFromCommandLine rows, Engine proxy tunnel row, Console anyauth tests now pin Basic is answered, no NTLM.
- Console tests: default (null) with extensions on sends Type 1 then Type 3 for `--ntlm` and `--proxy-ntlm`; `CURL_EXTENSIONS=0` refuses all three options with exit 2. `CurlComposition.CreateRunner` (connector overload) gained `readEnvironmentVariable`.
- `--ai-help` refusal line now says it works by default as an extension and is refused with `CURL_EXTENSIONS=0`; README gained a sentence.
- The 53 NTLM-only upstream cases do not return to `PassingUpstreamCases.txt`: the harness gates them on the `NTLM` feature, which `-V` must not list.
- Not changed: Curl.Api command-line requests carry no authentication; mail and LDAP (BL-6743).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 146ecb1c b6ac1cc9 d0ed1177 33e33977 9626d54d.
- 2026-12-16: Doing -> Done. --ntlm and --proxy-ntlm work by default as the Curl.Extension.Ntlm option extension; CURL_EXTENSIONS=0 refuses them as curl 8.24.0 (ADR-1644)
