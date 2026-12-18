---
id: BL-6868
title: NuGet managed debugging: portable PDBs, Source Link, deterministic CI builds and .snupkg symbol packages for every Surly package
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Directory.Build.props, .github/workflows/release.yml]
requirement: none
created: 2026-12-17
completed:
---
# BL-6868 — NuGet managed debugging: portable PDBs, Source Link, deterministic CI builds and .snupkg symbol packages for every Surly package

## Goal

A developer who references any Surly.* package from nuget.org can step into Curl's source: every managed assembly ships a portable PDB in a matching `.snupkg`, with Source Link to the exact GitHub commit, built deterministically, and every package stays consumable by a `PublishAot=true` application.

## Context

Stewart's requirement (2026-12-17): "NuGet debugging" plus "Native AOT compatibility" — AOT compatibility and consumer debugging are both mandatory and release-blocking. This task is part 1 of 4 (BL-6868 managed symbols, BL-6869 native AOT symbols, BL-6870 AOT consumer validation, BL-6871 dual debugging validation and docs).

Today: `Directory.Build.props` sets `IsAotCompatible=true` for every production project and `VerifyAotCompatibility` fails the build otherwise (keep it). `release.yml` packs Surly.Curl (Curl.Console tool + RID packages), Surly.Curl.Mcp, Surly.Curl.Api and Surly.Libcurl (`BundledProjectReferencesPrivateAssets=all`) and pushes `.nupkg` with `dotnet nuget push` (Trusted Publishing, ADR-1443). No symbol packages, no explicit Source Link or CI-deterministic settings.

The .NET 8+ SDK includes Source Link for GitHub, so no package is added (BCL-only rule; adding a package needs Stewart). Use shared MSBuild configuration in `Directory.Build.props`, applied to packable production projects only:
- `DebugType=portable`, `IncludeSymbols=true`, `SymbolPackageFormat=snupkg`, `PublishRepositoryUrl=true`, `EmbedUntrackedSources=true`, `Deterministic=true`, `ContinuousIntegrationBuild=true` when `GITHUB_ACTIONS=true`;
- repository metadata (`RepositoryUrl`, `RepositoryType`, commit) in every package's nuspec;
- bundled project-reference assemblies (Curl.Api, Libcurl bundle their UnitLibraries) must have their PDBs inside the `.snupkg` too.
`release.yml`: push each `.snupkg` beside its `.nupkg` (`dotnet nuget push` pushes a sibling `.snupkg` automatically when present — verify), and upload the `.snupkg` files as release assets. Release optimizations stay on; no public API change; no `PublishAot` on ordinary library projects.

`release.yml` is not a guard file; `ci.yml` is (changes only through the `audit` branch) — any CI check belongs to BL-6870/BL-6871.

## Acceptance criteria

- [ ] `dotnet pack -c Release` of Curl.Api, Libcurl, Curl.Mcp and Curl.Console produces a `.snupkg` beside each `.nupkg`, holding a portable PDB for every managed assembly in the `.nupkg` (bundled UnitLibraries included).
- [ ] Each PDB carries Source Link JSON pointing at `https://raw.githubusercontent.com/StewartScottRogers/Curl/<commit>/...` and the package nuspec has repository url, type and commit.
- [ ] Two clean packs of the same commit with `ContinuousIntegrationBuild=true` give byte-identical assemblies (deterministic).
- [ ] `release.yml` pushes the `.snupkg` files to nuget.org with their packages and attaches them to the GitHub release.
- [ ] The build stays warning-free with `IsAotCompatible=true`; no package is added; `VerifyAotCompatibility` still passes.
- [ ] A short note in the Notes says how this was verified (commands and outputs).

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: da0eba4a 1c6b9249 5f837d9d 82bc767c 799121b4 2c3cfece.
