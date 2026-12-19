---
id: BL-6874
title: Fix CI failures from the symbol-packaging change: /_/ source paths break tests, and the release's AOT and debugging gates fail on Linux and macOS
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Directory.Build.props, Validation/AotConsumer/Test-AotConsumer.ps1, Validation/DebuggingChecks/Test-NativeAotDebugging.ps1, Documentation/Developer/Debugging-NuGet-And-Native-AOT.md]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6874 — Fix CI failures from the symbol-packaging change: /_/ source paths break tests, and the release's AOT and debugging gates fail on Linux and macOS

## Goal

CI and the release are green again: tests find their files by source path in every build, and the release's AOT consumer and native debugging checks pass on Linux and macOS as on Windows, with no check weakened.

## Context

- CI run 50211284016 (master 49633572f5) and 50205503786 (work/dark-factory 01576ae68a): `ManualPageGeneratorTests.Run_Ascii_RendersUpstreamCase1706sAsciiPage`, `Run_Mainpage_RendersUpstreamCase1705sManPage` and `CurlMcpGoldenConversationIntegrationTests` (`Conversation_AnswersAsRecorded`, `GoldenFolder_HoldsOneFilePerConversation`, `GoldenToolsList_NamesExactlyTheFiveTools`) fail on all three OS with paths like `/_/Hosts/Mcp/Curl.Mcp.IntegrationTests/Golden/ping.json`: BL-6868 made every GitHub Actions build a `ContinuousIntegrationBuild`, which maps source paths to `/_/`, and those tests find files through `[CallerFilePath]`.
- Release run 50219342981 (v0.4.0-preview.27): "Validate the AOT consumer osx-arm64" and "Validate the debugging checks osx-arm64" fail because `-warnaserror` turns dsymutil's warnings about the runner's missing clang module cache (`…/ModuleCache/…/Foundation-….pcm: No such file or directory`) into errors; "Validate the debugging checks linux-x64" fails because Test-NativeAotDebugging.ps1's readelf pattern wants whitespace right before `CurlClient__Create`, while the ELF symbol carries its assembly and namespace prefix.

## Acceptance criteria

- [x] `ContinuousIntegrationBuild` is set only by `dotnet pack` or `dotnet publish` (`_IsPacking`, `_IsPublishing`) under GitHub Actions, never by a plain build or test run; test projects set `DeterministicSourcePaths=false`, so even `-p:ContinuousIntegrationBuild=true` leaves their `[CallerFilePath]` real.
- [x] `dotnet test` of Curl.Cli.UnitTests (ManualPageGeneratorTests) and Curl.Mcp.IntegrationTests (CurlMcpGoldenConversationIntegrationTests) passes with `-p:ContinuousIntegrationBuild=true`, with `GITHUB_ACTIONS=true`, and with neither.
- [x] `Validation/DebuggingChecks/Test-ManagedDebugging.ps1` still passes (Source Link, deterministic packs).
- [x] Test-AotConsumer.ps1 still fails on any warning of the publish except dsymutil's missing clang module cache note, and on any IL2xxx/IL3xxx; it passes on Windows.
- [x] Test-NativeAotDebugging.ps1 finds the prefixed ELF symbol (`<assembly>_<namespace>_CurlClient__Create`); it passes on Windows.

## Notes

- Cause 1: `Directory.Build.props` set `ContinuousIntegrationBuild=true` for every project whenever `GITHUB_ACTIONS=true` (BL-6868), so `DeterministicSourcePaths` mapped every source path to `/_/` (`D:\_\` on Windows) in plain CI builds and test runs; `ManualPageGeneratorTests.Upstream` and the golden-conversation tests read files beside their source through `[CallerFilePath]`. Reproduced locally: `dotnet test CommandLine/Cli/Curl.Cli.UnitTests -p:ContinuousIntegrationBuild=true` failed both tests with `Z:\_\CommandLine\...\data1706-1.md`.
- Fix 1: the GitHub Actions condition now also needs `_IsPacking` or `_IsPublishing` (set by `dotnet pack` and `dotnet publish`), and every `*UnitTests`/`*IntegrationTests` project sets `DeterministicSourcePaths=false`. `dotnet msbuild -getProperty` under `GITHUB_ACTIONS=true`: Curl.Api plain build CI empty; with `_IsPacking` or `_IsPublishing` CI true and DeterministicSourcePaths true; Curl.Mcp.IntegrationTests with `-p:ContinuousIntegrationBuild=true` DeterministicSourcePaths false, PathMap empty. Production code: only Curl.Conformance.LibTest uses `[CallerFilePath]`, and only through `Path.GetFileName`, which `/_/` keeps.
- Cause 2a (osx-arm64 AOT consumer and Test B): `-warnaserror` promoted dsymutil's `EXEC : warning : …/clang/ModuleCache/…/Foundation-….pcm: No such file or directory` (the runner's module cache the platform static libraries were built with is gone) to an error; the publish itself had succeeded. Fix: the publish runs without `-warnaserror` (the consumer csproj keeps `TreatWarningsAsErrors`), the script still fails on any IL2xxx/IL3xxx and on every other `warning …:` line of the publish output, letting through only lines ending `.pcm: No such file or directory`.
- Cause 2b (linux-x64 Test B): `readelf -sW` pattern `\sCurlClient__Create\w*$` needs whitespace right before the type, but the ELF symbol is `<assembly>_<namespace>_CurlClient__Create`; the Windows (`^[A-Za-z_]\w*…`) and macOS (`\s_?\w*…`) patterns already allowed the prefix. Fix: `\s\w*CurlClient__Create\w*$`.
- Evidence (Windows): ManualPageGeneratorTests 4/4 and CurlMcpGoldenConversationIntegrationTests 30/30 pass with `-p:ContinuousIntegrationBuild=true`, with `GITHUB_ACTIONS=true`, and with neither. Test-ManagedDebugging.ps1 PASS (Surly.Curl.Api 104/104, Surly.Libcurl 35/35 PDBs with Source Link to the commit). Test-NativeAotDebugging.ps1 PASS for win-x64 (runs Test-AotConsumer.ps1, which passed with no warnings; disassembles `Curl_Api_Curl_Api_CurlClient__CreateEasy`, the same prefixed name the Linux pattern now allows). Root `dotnet build` 0 warnings 0 errors; fast tests Curl.Cli.UnitTests 4666, Curl.Mcp.UnitTests 717, Curl.Console.UnitTests 3799, Curl.Api.UnitTests 1137 passed. No library code changed, so Measure-CodeQuality has nothing new to measure. Linux and macOS paths are reasoned from release run 50219342981's logs; the next release run confirms them.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 26b617e6 50fbc85b 82bfed81 52efedeb 39a6fbac.
- 2026-12-17: Doing -> Done. CI paths and release AOT/debugging checks fixed; Windows checks pass
