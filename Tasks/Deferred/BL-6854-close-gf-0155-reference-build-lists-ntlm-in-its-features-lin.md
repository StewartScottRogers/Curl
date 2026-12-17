---
id: BL-6854
title: Close GF-0155: Reference build lists NTLM in its Features line; Curl's Linux/macOS FeaturesLine does not (on linux)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-16
completed:
---
# BL-6854 — Close GF-0155: Reference build lists NTLM in its Features line; Curl's Linux/macOS FeaturesLine does not (on linux)

## Goal

Curl behaves as curl 8.24.0 does for every item of gap finding GF-0155 (Reference build lists NTLM in its Features line; Curl's Linux/macOS FeaturesLine does not), so a later gap analysis measures each of `features:NTLM` as `match`.

## Context

- Finding: GF-0155, filed by the gap analysis office (ADR-0433).
- Area: features. Severity: High. Introduced in: not stated upstream.
- Platform: linux, measured against curl 8.24.0 built from the release tarball with OpenSSL by the gap-platforms workflow (.github/workflows/gap-platforms.yml, ADR-0505). This gap is linux's own: Windows does not show it.
- Lanes test only on Windows, so a lane cannot see this gap pass locally. The proof is the gap-platforms workflow (run it on the branch: gh workflow run gap-platforms.yml -f ref=<branch>) or the CI job on linux passing a test that pins each item; write those tests platform-neutral or mark them for linux.
- Items: `features:NTLM`.
- Targeted curl version: 8.24.0 (Gap/Baselines/target.json).
- Yardstick: `docs/cmdline-opts/version.md` in the curl 8.24.0 release tarball.
- The gap closes only when a later gap analysis re-measures every item as `match` (ADR-0433 decision 5), never because this task reaches Done.

Evidence, copied from the finding:

Measurement item features:NTLM: state gap, expected listed, actual not listed (evidence: curl -V Features: line). Curl's FeaturesLine in CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs:49 is 'Features: alt-svc AsynchDNS brotli GSS-API HSTS HTTP2 HTTP3 HTTPS-proxy IDN IPv6 Kerberos Largefile libz PSL SPNEGO SSL SSLS-EXPORT threadsafe UnixSockets zstd', which has no NTLM. Reproduce on Linux from the repository root: curl -V | Select-String '^Features:' (then check for NTLM). Whole tool: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

Suggestion, copied from the finding:

Curl already serves NTLM, so the line should list it: the hand-built Curl.Ntlm.UnitLibrary (Security/Ntlm) is used by the hand-built factory in Transfer/Engine/Curl.Engine.UnitLibrary/HandBuiltNtlmSecurityContextFactory.cs, and Networking's proxy NTLM tests cover the proxy side. Add NTLM to the Linux/macOS FeaturesLine in Curl.Cli.UnitLibrary's CurlVersionText.cs at the position upstream's Features line uses, and pin the Linux line in Curl.Cli.UnitTests. Leave WindowsFeaturesLine to the Windows analyst. Confirm the Linux probe passes before listing it.

## Acceptance criteria

- [ ] `features:NTLM`: Curl answers what curl 8.24.0 answers on linux, `listed`, so the item measures `match`.
- [ ] The gap-platforms workflow run on the branch (or the CI job on linux) passes for the named items; lanes test only on Windows, so a green Windows run alone does not close this task.
- [ ] `dotnet build -warnaserror` is clean and the fast tests (`dotnet test --filter "TestCategory!=Integration"`) are green.
- [ ] When an option is added or changed, `curl --ai-help` is kept right (CLAUDE.md).

## Notes

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Deferred. Finding closed on the 8.24.0 re-measure (gap run 2026-12-16_1923, gap-platforms run 49976025154); filed from a stale 8.23.0 target. Revisit only if the finding reopens.
