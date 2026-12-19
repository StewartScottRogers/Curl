---
id: BL-6870
title: Native AOT consumer validation: a separate app references the packed Surly packages, publishes with PublishAot on Windows, Linux and macOS with zero AOT or trim warnings, and runs
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Validation/AotConsumer]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6870 — Native AOT consumer validation: a separate app references the packed Surly packages, publishes with PublishAot on Windows, Linux and macOS with zero AOT or trim warnings, and runs

## Goal

A separate consumer application that references the freshly packed Surly.Curl.Api and Surly.Libcurl packages (not project references) publishes with `PublishAot=true` on Windows, Linux and macOS with zero AOT and trim warnings, runs, and exercises the packaged library successfully — and a release cannot ship if it fails.

## Context

Part 3 of 4 of Stewart's "Native AOT compatibility + NuGet debugging" requirement (2026-12-17); see BL-6868. Depends on nothing but benefits from BL-6868 (snupkg) landing first.

- Put the consumer outside the solution's production projects, e.g. `Validation/AotConsumer/AotConsumer.csproj` (not in `Curl.slnx` as a production project; it consumes packages from a local feed folder produced by `dotnet pack`). It must not be a `*.UnitLibrary` and must not break `VerifyAotCompatibility` / `VerifyIntegrationTestPlacement` (check how Directory.Build.props classifies it; give it its own `Directory.Build.props` stop-file if needed).
- The app performs a real loopback transfer through Curl.Api (and one call through Libcurl), so "functions correctly" is checked, not just "starts"; exit 0 only on success.
- A PowerShell script (`Validation/AotConsumer/Test-AotConsumer.ps1` with a `.sh` launcher per CLAUDE.md) packs the libraries to a temp feed, restores the consumer from it, `dotnet publish -c Release -r <rid> -p:PublishAot=true -warnaserror`, runs the binary, and fails on any IL2xxx/IL3xxx warning.
- Wire it into `release.yml` as a gate before any `nuget push` (per RID runner: win-x64, linux-x64, osx-arm64). CI (`ci.yml`) is a guard file — if a PR-time job is wanted, note it in Notes for an interactive session to do on the `audit` branch.
- Fix any AOT/trim warning the consumer exposes in the libraries (no Reflection.Emit, no unbounded dynamic loading, prefer static typing / source generators / explicit serialization metadata); never suppress a warning without a written justification.

## Acceptance criteria

- [x] `Validation/AotConsumer` exists, references Surly.Curl.Api and Surly.Libcurl by package version from a local feed, and does a loopback transfer.
- [x] `Test-AotConsumer.ps1` publishes it with `PublishAot=true` and `-warnaserror` and runs it; it passes on Windows locally (output in Notes).
- [x] `release.yml` runs it on win-x64, linux-x64 and osx-arm64 before pushing to nuget.org, and a failure stops the push.
- [x] Any AOT/trim warning found is fixed in the library, with a focused unit test where behaviour changed; quality gates hold.

## Notes

- Consumer: `Validation/AotConsumer` (own stop-file `Directory.Build.props` and `Directory.Packages.props`, so the repository's production-project checks and central package management do not apply; not in `Curl.slnx`, so `dotnet build` at the root never restores it; the root build stays clean, 0 warnings). It references `Surly.Curl.Api` and `Surly.Libcurl` by `$(SurlyVersion)` from a local feed, runs a loopback HTTP server (TcpListener), fetches through `CurlClient` and through `CurlEasy` (Libcurl), and exits 0 only when both got the body.
- Script: `Validation/AotConsumer/Test-AotConsumer.ps1` (+ `.sh` launcher): packs both libraries to a temp feed (unique prerelease version, isolated package cache), `dotnet publish -c Release -r <rid> -p:PublishAot=true -warnaserror` with `TrimmerSingleWarn=false`, fails on any `IL2xxx`/`IL3xxx` in the output, runs the native binary with no .NET runtime on `DOTNET_ROOT`. Works under Windows PowerShell 5.1 and pwsh.
- Windows local run (win-x64): "Curl.Api got: hello from the aot consumer / Libcurl got: hello from the aot consumer / AOT consumer: both transfers succeeded. / PASS: AotConsumer published native AOT for win-x64 with no AOT or trim warnings, and both transfers succeeded."
- AOT/trim warnings found in the libraries: none (the packages published with zero IL2xxx/IL3xxx, even with per-warning output), so no library change and no new unit test.
- `release.yml`: new job `validate-aot-consumer` (win-x64 windows-latest, linux-x64 ubuntu-22.04, osx-arm64 macos-latest) runs the script; the `release` job (GitHub release and nuget.org push) `needs` it, so a failure stops both. The PR path filter also watches `Validation/AotConsumer/**`.
- For an interactive session on the `audit` branch: `ci.yml` is a guard file; if a PR-time run is wanted, add a job calling `./Validation/AotConsumer/Test-AotConsumer.ps1` (win/linux/macOS). Not done here.

- Consumer: `Validation/AotConsumer` (own stop-file `Directory.Build.props` and `Directory.Packages.props`, so the repository's production-project checks and central package management do not apply; not in `Curl.slnx`, so `dotnet build` at the root never restores it; the root build stays clean, 0 warnings). It references `Surly.Curl.Api` and `Surly.Libcurl` by `$(SurlyVersion)` from a local feed, runs a loopback HTTP server (TcpListener), fetches through `CurlClient` and through `CurlEasy` (Libcurl), and exits 0 only when both got the body.
- Script: `Validation/AotConsumer/Test-AotConsumer.ps1` (+ `.sh` launcher): packs both libraries to a temp feed (unique prerelease version, isolated package cache), `dotnet publish -c Release -r <rid> -p:PublishAot=true -warnaserror` with `TrimmerSingleWarn=false`, fails on any `IL2xxx`/`IL3xxx` in the output, runs the native binary with no .NET runtime on `DOTNET_ROOT`. Works under Windows PowerShell 5.1 and pwsh.
- Windows local run (win-x64): "Curl.Api got: hello from the aot consumer / Libcurl got: hello from the aot consumer / AOT consumer: both transfers succeeded. / PASS: AotConsumer published native AOT for win-x64 with no AOT or trim warnings, and both transfers succeeded."
- AOT/trim warnings found in the libraries: none (the packages published with zero IL2xxx/IL3xxx, even with per-warning output), so no library change and no new unit test.
- `release.yml`: new job `validate-aot-consumer` (win-x64 windows-latest, linux-x64 ubuntu-22.04, osx-arm64 macos-latest) runs the script; the `release` job (GitHub release and nuget.org push) `needs` it, so a failure stops both. The PR path filter also watches `Validation/AotConsumer/**`.
- For an interactive session on the `audit` branch: `ci.yml` is a guard file; if a PR-time run is wanted, add a job calling `./Validation/AotConsumer/Test-AotConsumer.ps1` (win/linux/macOS). Not done here.

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 987c6d54 f24e0291 33d7df10 1393e15a.
- 2026-12-17: Doing -> Done. AOT consumer, script and release gate done
