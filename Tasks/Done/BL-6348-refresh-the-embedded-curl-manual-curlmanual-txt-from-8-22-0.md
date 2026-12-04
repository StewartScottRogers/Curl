---
id: BL-6348
title: Refresh the embedded curl manual (CurlManual.txt) from 8.22.0 to 8.23.0 so curl -h <option> matches upstream case 1710
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary/CurlManual.txt, Curl.Cli.UnitTests]
requirement: none
created: 2026-12-03
completed: 2026-12-03
---
# BL-6348 — Refresh the embedded curl manual (CurlManual.txt) from 8.22.0 to 8.23.0 so curl -h <option> matches upstream case 1710

## Goal

`curl -h <option>` prints the option's section of curl 8.23.0's manual, so upstream 8.23.0 case 1710 (`curl -h --no-clobber` against the generated curl.txt) passes.

## Context

- BL-6347 made `UpstreamTest1707Script` generate `docs/cmdline-opts/curl.txt` as upstream's build does when the tree lacks it. Against the extracted 8.23.0 tree cases 1707 and 1708 pass; 1710 fails with `curl -h --no-clobber is 20 lines, curl.txt says 25 lines`, because `Curl.Cli.UnitLibrary/CurlManual.txt` is still the 8.22.0 manual (BL-2137, ADR-0069).
- Regenerating the 8.23.0 page (`managen -d docs/cmdline-opts -I include ascii $(DPAGES)`, which `UpstreamTest1707Script.ReadManualAsync` does) differs from `CurlManual.txt` in about 73 lines: the `--no-clobber` extension rule, `--output-dir`, `--retry`, `--ssl-sessions`, `--continue-at`, a key-extraction example and the version line.
- Replacing the file breaks the Curl.Cli tests that pin the 8.22.0 measured bytes (`CurlManualTests`, `CurlOptionManualSectionTests`); they and the measured fixtures under `Curl.Cli.UnitTests` need re-measuring against real curl 8.23.0 (the Schannel build on Windows), per ADR-0069's "a new curl version means refreshing" list.

## Acceptance criteria

- [x] `Curl.Cli.UnitLibrary/CurlManual.txt` is curl 8.23.0's manual, LF line ends, equal to what `managen ... ascii` writes for the 8.23.0 option documents.
- [x] The Curl.Cli tests that pin the manual's measured bytes are re-measured against curl 8.23.0 and green; `--manual`, `-h <option>` and `--ai-help` stay right.
- [x] Upstream 8.23.0 case 1710 passes through the harness against the extracted 8.23.0 tree.
- [x] `dotnet build -warnaserror` is clean, the Cli fast tests are green and `Measure-CodeQuality.ps1 -Library Curl.Cli.UnitLibrary` shows 0 members outside a gate.

## Notes

## Log

- 2026-12-03: Created.
- 2026-12-03: Backlog -> Doing. Criteria at claim: 9eefab5d 1675346f a0087ff9 b5710acc.
- 2026-12-03: Doing -> Done. Manual refreshed to 8.23.0; Cli, Console, Conformance fast tests green; 0 quality failures
