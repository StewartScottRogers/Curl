---
id: BL-6347
title: Close GF-0125: Upstream source-check and help-text cases fail because the gap run's release folder lacks the source files their perl-script interpreters read
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
requirement: none
created: 2026-12-03
completed:
---
# BL-6347 — Close GF-0125: Upstream source-check and help-text cases fail because the gap run's release folder lacks the source files their perl-script interpreters read

## Goal

Upstream curl 8.23.0 cases 1707, 1708 and 1710 pass through the conformance harness against the release's source tree, and no perl-script interpretation throws when a file it reads under %SRCDIR is missing.

## Context

- The gap office fixed the main cause interactively on the `gap` branch: `Get-UpstreamRelease.ps1` now extracts the whole tarball (PR #459). With the full tree, 15 of GF-0125's 19 cases pass. 1705 passes on work/dark-factory, where `UpstreamCaseRunner.CurlVersion` is already 8.23.0 (BL-6188). Lanes must not read or change `Gap/`; this description is all the context needed.
- Still failing: 1707, 1708 and 1710, with `FileNotFoundException` for `docs/cmdline-opts/curl.txt`. The tarball does not contain that file. Upstream generates it at build time: `ASCIIPAGE = curl.txt` in `docs/cmdline-opts/Makefile.am`, made by `scripts/managen` from `docs/cmdline-opts/*.md`, and `scripts/maketgz` deletes any stale copy. The harness already interprets managen (`UpstreamManagenScript`), and `Curl.Conformance.UnitTests/CurlTestCases/Original` may hold a copy.
- Make `UpstreamTest1707Script`, or whatever 1707, 1708 and 1710 run, produce `curl.txt` the way upstream's build does when the source tree lacks it.
- Hardening, as GF-0125 suggests: each perl-script interpretation that reads under %SRCDIR reports the case Skipped, with a reason naming the missing upstream file, instead of throwing `DirectoryNotFoundException` or `FileNotFoundException`. Per ADR-0490, such a skipped case is then excluded as upstream-source-check, not counted as a gap. The scripts are `UpstreamTest1119Script`, `UpstreamTest1135Script`, `UpstreamTest1139Script`, `UpstreamTest1165Script`, `UpstreamTest1167Script`, `UpstreamTest1177Script`, `UpstreamTest1222Script`, `UpstreamTest1276Script`, `UpstreamTest1477Script`, `UpstreamTest1486Script`, `UpstreamTest1544Script`, `UpstreamTest745Script`, `UpstreamManagenScript` and `UpstreamTest1707Script`.
- The 8.23.0 tarball, fully extracted, is at `%LOCALAPPDATA%\Curl\gap\upstream\8.23.0`.
- GF-0125 closes only when a later gap run re-measures every item as `match`, never because this task reaches Done.

## Acceptance criteria

- [ ] Upstream 8.23.0 cases 1707, 1708 and 1710 pass through the harness against the extracted 8.23.0 tree, with `curl.txt` generated as upstream's build does. Unit tests cover the generation.
- [ ] Each listed perl-script interpretation skips with a reason naming the missing file when a file or folder it reads is absent. A focused unit test per script gives it a source folder that lacks that file.
- [ ] `dotnet build -warnaserror` is clean, the Conformance fast tests are green, and `Measure-CodeQuality.ps1 -Library Curl.Conformance.UnitLibrary` shows 0 members outside a gate.
## Notes

## Log

- 2026-12-03: Created.
