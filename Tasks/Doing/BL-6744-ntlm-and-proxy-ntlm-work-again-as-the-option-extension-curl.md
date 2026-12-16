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
completed:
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

- [ ] By default `--ntlm -u u:p` sends Type 1, then Type 3 on the same connection (ADR-0181), and `--proxy-ntlm` does so for a `407` (ADR-0270); pinned in unit tests.
- [ ] With `CURL_EXTENSIONS=0` all of BL-6742's refusal tests pass.
- [ ] `--anyauth` picks no NTLM and `curl -V` lists no `NTLM`, with extensions on or off.
- [ ] `--ai-help` and the root `README.md` describe the two options as an extension.
- [ ] The new library is within all four quality gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 146ecb1c b6ac1cc9 d0ed1177 33e33977 9626d54d.
