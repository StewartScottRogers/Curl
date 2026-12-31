---
id: GF-0135
title: Curl's -V lists the rtsp scheme and the Windows reference build does not
area: protocols
platform: windows
key: protocols:rtsp-not-in-reference
severity: Medium
status: closed
scope: target
introduced-in:
opened: 2026-12-11_1627
closed: 2026-12-11_1826
regression: false
items: [protocols:rtsp]
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests]
task:
tasks: []
---
# GF-0135 - Curl's -V lists the rtsp scheme and the Windows reference build does not

## Summary

Curl differs from upstream curl in protocols: Curl's -V lists the rtsp scheme and the Windows reference build does not.

## Evidence

protocols:rtsp: expected "not listed", actual "listed" (item evidence: curl -V Protocols: line). Curl's CurlVersionText.ProtocolsLine in CommandLine/Cli/Curl.Cli.UnitLibrary contains rtsp. Reproduce: powershell -NoProfile -File Gap\Tools\Measure-VersionGap.ps1 -OutDirectory $env:TEMP\gap

## Suggestion

Remove rtsp from the ProtocolsLine constant in CommandLine/Cli/Curl.Cli.UnitLibrary/CurlVersionText.cs, and update the matching assertions in Curl.Cli.UnitTests. Per ADR-0021 Decision 6, -V lists only what the reference build of this platform lists; the precedent is ADR-0523, which removed smb and smbs from ProtocolsLine. Before changing the shared constant, check the linux and macos measurements: ADR-0523 made ProtocolsLine one line for every platform, so if the Linux or macOS reference lists rtsp, the removal needs a platform-specific line.

## Measurements

- 2026-12-11_1627: 1 of 1 items are gaps.
- 2026-12-11_1826: 0 of 1 items are gaps.
- 2026-12-16_1923: 0 of 1 items are gaps.
- 2026-12-17_1320: 0 of 1 items are gaps.
- 2026-12-18_1134: 0 of 1 items are gaps.
- 2026-12-18_2049: 0 of 1 items are gaps.
- 2026-12-28_2044: 0 of 1 items are gaps.
- 2026-12-31_0906: 0 of 1 items are gaps.

## Log

- 2026-12-11_1627: Opened by gap-protocols.
- 2026-12-11_1826: Closed: run 2026-12-11_1826 measured every item as match or excluded on windows.
