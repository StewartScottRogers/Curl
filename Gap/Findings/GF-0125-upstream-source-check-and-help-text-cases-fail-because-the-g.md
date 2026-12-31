---
id: GF-0125
title: Upstream source-check and help-text cases fail because the gap run's release folder lacks the source files their perl-script interpreters read
area: behaviour
platform: windows
key: behaviour:gap-release-extraction-lacks-upstream-source-tree
severity: High
status: closed
scope: target
introduced-in:
opened: 2026-12-03_1909
closed: 2026-12-03_2150
regression: false
items: [behaviour:test1119, behaviour:test1135, behaviour:test1139, behaviour:test1165, behaviour:test1167, behaviour:test1177, behaviour:test1222, behaviour:test1276, behaviour:test1279, behaviour:test1477, behaviour:test1478, behaviour:test1486, behaviour:test1544, behaviour:test1705, behaviour:test1706, behaviour:test1707, behaviour:test1708, behaviour:test1710, behaviour:test745]
touches: [Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests]
task: BL-6347
tasks: [BL-6347]
---
# GF-0125 - Upstream source-check and help-text cases fail because the gap run's release folder lacks the source files their perl-script interpreters read

## Summary

Curl differs from upstream curl in behaviour: Upstream source-check and help-text cases fail because the gap run's release folder lacks the source files their perl-script interpreters read.

## Evidence

Every item expects 'upstream test<N> passes'. actual: test1119/1135/1167/1279/1477 'curl threw DirectoryNotFoundException: Could not find a part of the path ...work-windows/upstream-release/include/curl'; test1139/1177/1544 the same for include/curl/curl.h; test745 for include/curl/typecheck-gcc.h; test1165 for .../upstream-release/m4; test1276 'curl threw FileNotFoundException: Could not find file .../upstream-release/lib/optiontable.pl'; test1707/1708/1710 'curl threw FileNotFoundException: Could not find file .../upstream-release/docs/cmdline-opts/curl.txt'; test1222 '<verify><errorcode>: expected exit code 0, got 255'; test1486 '<verify><stdout> differs at byte 0 (line 1): expected "OK\n", got "problems to extract variables\n"'; test1478 '<verify><stdout> differs at byte 0 (line 1): expected the end, got "/****..."'; test1705 and test1706 '<verify><stdout> differs at byte 0 (line 1): expected ".\\\" ****..." / "DESCRIPTION\n", got the end'. The release folder C:/Users/Stewart Rogers/AppData/Local/Curl/gap/upstream/8.23.0 holds only COPYING, docs, lib (strerror.c) and tests (data, certs): Gap/Tools/Get-UpstreamRelease.ps1 line 260 extracts only "$sourceRoot/docs" "$sourceRoot/tests/data" "$sourceRoot/tests/certs" "$sourceRoot/lib/strerror.c" "$sourceRoot/COPYING". Commit 779f519c2d made Gap/Tools/Measure-UpstreamCases.cs pass UpstreamPerlCommandScripts to the runner, so these cases now run (and fail) where every run up to 2026-12-03_1618 skipped them and the converter excluded them as upstream-source-check (24 on windows). Reproduce from the repository root: dotnet run --file Gap/Tools/Measure-UpstreamCases.cs -- "$env:LOCALAPPDATA/Curl/gap/upstream/8.23.0/tests/data" $env:TEMP/raw.json 1119,1135,1139,1165,1167,1177,1222,1276,1279,1477,1478,1486,1544,1705,1706,1707,1708,1710,745

## Suggestion

Measurement-side cause; Curl's tool output is not involved. (1) Office fix, filed interactively: widen the tar extraction in Gap/Tools/Get-UpstreamRelease.ps1 to the whole release tree, or at least include/, src/, lib/, m4/, scripts/, the tests/*.pl scripts and docs/ (with docs/cmdline-opts/curl.txt, generating it with the managen interpretation when the tarball lacks it, as Curl.Conformance.UnitTests/CurlTestCases/Original holds it). Then delete the cached 8.23.0 folder's .complete marker so the next run re-extracts. (2) Curl-side fix, so a partial tree never shows up as a behaviour gap again: in Curl.Conformance.UnitLibrary, make each perl command script interpretation (UpstreamTest1119Script, UpstreamTest1135Script, UpstreamTest1139Script, UpstreamTest1165Script, UpstreamTest1167Script, UpstreamTest1177Script, UpstreamTest1222Script, UpstreamTest1276Script, UpstreamTest1477Script, UpstreamTest1486Script, UpstreamTest1544Script, UpstreamTest745Script, UpstreamManagenScript, UpstreamTest1707Script) report the case Skipped with a reason naming the missing upstream file when a file or folder it reads under %SRCDIR is absent, instead of throwing DirectoryNotFoundException or FileNotFoundException or producing wrong stdout. Add a focused test per script in Curl.Conformance.UnitTests that gives it a source folder missing that file. Explained by ADR-0490: a <command type="perl"> case that never names %CURL is excluded as upstream-source-check when skipped. Once the scripts skip on a missing tree, those cases fall back to that exclusion. ADR-0747 keeps case 1478 off the ratchet, which does not remove it from this group.

## Measurements

- 2026-12-03_1909: 19 of 19 items are gaps.
- 2026-12-03_2150: 0 of 19 items are gaps.
- 2026-12-06_1618: 0 of 19 items are gaps.
- 2026-12-06_1744: 0 of 19 items are gaps.
- 2026-12-11_1627: 0 of 19 items are gaps.
- 2026-12-11_1826: 0 of 19 items are gaps.
- 2026-12-16_1923: 0 of 19 items are gaps.
- 2026-12-17_1320: 0 of 19 items are gaps.
- 2026-12-18_1134: 0 of 19 items are gaps.
- 2026-12-18_2049: 0 of 19 items are gaps.
- 2026-12-28_2044: 0 of 19 items are gaps.
- 2026-12-31_0906: 0 of 19 items are gaps.

## Log

- 2026-12-03_1909: Opened by gap-behaviour.
- 2026-12-03_2012: Filed BL-6347.
- 2026-12-03_2150: Closed: run 2026-12-03_2150 measured every item as match or excluded on windows.
