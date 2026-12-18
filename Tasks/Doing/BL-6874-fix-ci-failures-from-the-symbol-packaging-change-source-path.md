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
completed:
---
# BL-6874 — Fix CI failures from the symbol-packaging change: /_/ source paths break tests, and the release's AOT and debugging gates fail on Linux and macOS

## Goal

CI and the release are green again: tests find their files by source path in every build, and the release's AOT consumer and native debugging checks pass on Linux and macOS as on Windows, with no check weakened.

## Context

- CI run 50211284016 (master 49633572f5) and 50205503786 (work/dark-factory 01576ae68a): `ManualPageGeneratorTests.Run_Ascii_RendersUpstreamCase1706sAsciiPage`, `Run_Mainpage_RendersUpstreamCase1705sManPage` and `CurlMcpGoldenConversationIntegrationTests` (`Conversation_AnswersAsRecorded`, `GoldenFolder_HoldsOneFilePerConversation`, `GoldenToolsList_NamesExactlyTheFiveTools`) fail on all three OS with paths like `/_/Hosts/Mcp/Curl.Mcp.IntegrationTests/Golden/ping.json`: BL-6868 made every GitHub Actions build a `ContinuousIntegrationBuild`, which maps source paths to `/_/`, and those tests find files through `[CallerFilePath]`.
- Release run 50219342981 (v0.4.0-preview.27): "Validate the AOT consumer osx-arm64" and "Validate the debugging checks osx-arm64" fail because `-warnaserror` turns dsymutil's warnings about the runner's missing clang module cache (`…/ModuleCache/…/Foundation-….pcm: No such file or directory`) into errors; "Validate the debugging checks linux-x64" fails because Test-NativeAotDebugging.ps1's readelf pattern wants whitespace right before `CurlClient__Create`, while the ELF symbol carries its assembly and namespace prefix.

## Acceptance criteria

- [ ] `ContinuousIntegrationBuild` is set only by `dotnet pack` or `dotnet publish` (`_IsPacking`, `_IsPublishing`) under GitHub Actions, never by a plain build or test run; test projects set `DeterministicSourcePaths=false`, so even `-p:ContinuousIntegrationBuild=true` leaves their `[CallerFilePath]` real.
- [ ] `dotnet test` of Curl.Cli.UnitTests (ManualPageGeneratorTests) and Curl.Mcp.IntegrationTests (CurlMcpGoldenConversationIntegrationTests) passes with `-p:ContinuousIntegrationBuild=true`, with `GITHUB_ACTIONS=true`, and with neither.
- [ ] `Validation/DebuggingChecks/Test-ManagedDebugging.ps1` still passes (Source Link, deterministic packs).
- [ ] Test-AotConsumer.ps1 still fails on any warning of the publish except dsymutil's missing clang module cache note, and on any IL2xxx/IL3xxx; it passes on Windows.
- [ ] Test-NativeAotDebugging.ps1 finds the prefixed ELF symbol (`<assembly>_<namespace>_CurlClient__Create`); it passes on Windows.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 26b617e6 50fbc85b 82bfed81 52efedeb 39a6fbac.
