---
id: BL-6688
title: Fix CI quality gates: members in Curl.Console, Curl.Cli and Curl.Engine outside the coverage and complexity gates
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineParser.cs, Hosts/Curl/Curl.Console/CurlCommandRunner.cs, Hosts/Curl/Curl.Console/RewindableStandardInputUploadStream.cs, Hosts/Curl/Curl.Console/WindowsOutputFileNameSanitizer.cs, Transfer/Engine/Curl.Engine.UnitLibrary/TransferInfoFromReport.Scheme.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6688 — Fix CI quality gates: members in Curl.Console, Curl.Cli and Curl.Engine outside the coverage and complexity gates

## Goal

Every member listed below is back inside the four quality gates (100% line and branch coverage, cyclomatic complexity <= 10, CRAP <= 30), so the CI "Quality gates" job passes again.

## Context

CI run 48665941158 (work/dark-factory, commit 84f22ff172, 2026-12-10) failed "Quality gates (windows-latest)": Measure-CodeQuality.ps1 reported these members outside a gate. They were changed by the fitness-review lanes of 2026-12-10 (tasks archived in Tasks/Done/2026-12-10), which ran unit tests but not the quality script. Complexity is measured from the coverage report (stricter than CA1502 for async methods and lambdas). Fix by splitting methods into well-named smaller ones and adding focused tests for uncovered lines and branches; never change behaviour, never touch CodeMetricsConfig.txt, never exclude code from coverage.

- CommandLineParser.PathExistsFollowingLinks (branch)
- CurlCommandRunner.EasyEffectiveMethodOf (branch)
- CurlCommandRunner.TransferOpeningUploadFileAsync (complexity)
- RewindableStandardInputUploadStream.Dispose (branch)
- WindowsOutputFileNameSanitizer.ReservedDeviceNameLength (complexity)
- TransferInfoFromReport.UrlRequestSchemeOf (complexity)

## Acceptance criteria

- [x] Each member above (or what it was split into) has 100% line and branch coverage and complexity <= 10, shown by running Measure-CodeQuality.ps1 for the affected libraries (or the coverage collector on their test projects) and quoted in Notes.
- [x] Behaviour is unchanged: the affected libraries' .UnitTests projects pass with --filter "TestCategory!=Integration", including every FitnessStd/FitnessExt test.
- [x] dotnet build -warnaserror is clean for the changed projects.

## Notes`n`nMeasured per test project (the coordinator asked for it: the whole-solution script crashes msbuild under six lanes): dotnet test of Curl.Cli, Curl.Engine, Curl.Console and Curl.Core UnitTests with the coverage collector, scored by Measure-CodeQuality.ps1 -SkipTestRun. None of the six members (or their new parts) is listed as failing: line and branch 100%, complexity <= 10. Fixes: PathExistsFollowingLinks drops its unreachable null branch (Path.Combine with ".."), EasyEffectiveMethodOf drops an unreachable null-report branch, RewindableStandardInputUploadStream.Dispose(false) pinned by a reflection test, and ReservedDeviceNameLength, UrlRequestSchemeOf and TransferOpeningUploadFileAsync are split. All four .UnitTests projects pass.`n
## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: d882e423 b78514e6 330152ad.
- 2026-12-10: Doing -> Done. members split or covered; measured inside the gates
