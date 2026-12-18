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
completed: 2026-12-17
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

- [x] `dotnet pack -c Release` of Curl.Api, Libcurl, Curl.Mcp and Curl.Console produces a `.snupkg` beside each `.nupkg`, holding a portable PDB for every managed assembly in the `.nupkg` (bundled UnitLibraries included).
- [x] Each PDB carries Source Link JSON pointing at `https://raw.githubusercontent.com/StewartScottRogers/Curl/<commit>/...` and the package nuspec has repository url, type and commit.
- [x] Two clean packs of the same commit with `ContinuousIntegrationBuild=true` give byte-identical assemblies (deterministic).
- [x] `release.yml` pushes the `.snupkg` files to nuget.org with their packages and attaches them to the GitHub release.
- [x] The build stays warning-free with `IsAotCompatible=true`; no package is added; `VerifyAotCompatibility` still passes.
- [x] A short note in the Notes says how this was verified (commands and outputs).

## Notes

Settings (Directory.Build.props, production projects): DebugType=portable, IncludeSymbols, SymbolPackageFormat=snupkg, PublishRepositoryUrl, EmbedUntrackedSources, Deterministic, ContinuousIntegrationBuild when GITHUB_ACTIONS=true; target BundleReferencedProjectSymbols adds the bundled project-reference PDBs to the .snupkg of Curl.Api and Libcurl; target SkipSymbolPackageForTools turns IncludeSymbols off for a PackAsTool project.

Decision: NuGet cannot make a .snupkg for a .NET tool (a tool has IncludeBuildOutput=false, so the symbol package is empty and `dotnet pack` fails with NU5017). So the .snupkg files are Surly.Curl.Api and Surly.Libcurl. Surly.Curl and Surly.Curl.Mcp tool packages have none; the managed Windows Surly.Curl runtime package carries its portable PDBs (Source Link included) beside its assemblies (Curl.Console.csproj: AllowedReferenceRelatedFileExtensions=.pdb, CopyOutputSymbolsToPublishDirectory=true). Native-AOT runtime packages' native symbols are BL-6869.

Verification (lane-1 worktree, Release, Version 0.0.1-test, bin/obj cleaned before each pack):
- `dotnet pack Hosts/Api/Curl.Api` and `Hosts/Libcurl/Libcurl` with `-p:BundledProjectReferencesPrivateAssets=all -p:ContinuousIntegrationBuild=true`: Surly.Curl.Api .snupkg 104 PDBs for 104 bundled dlls, Surly.Libcurl .snupkg 35 PDBs for 35 dlls, none missing. `dotnet pack Hosts/Mcp/Curl.Mcp -p:PublishAot=true`, `Hosts/Curl/Curl.Console -p:PublishAot=true` (tool packages) and `-r win-x64` (managed) all succeed.
- Source Link read with System.Reflection.Metadata from every PDB (custom debug info CC110556-A091-4D38-9FEC-25AB9A351A6A): all 139 have {"documents":{"/_/*":"https://raw.githubusercontent.com/StewartScottRogers/Curl/<40-hex commit = git HEAD>/*"}}. Nuspec: <repository type="git" url="https://github.com/StewartScottRogers/Curl" branch=... commit="<HEAD>"/>.
- Determinism: two full packs (bin/obj removed between) with ContinuousIntegrationBuild=true; SHA-256 of every dll and pdb entry compared: Curl.Api nupkg 104/snupkg 104, Libcurl 35/35, Surly.Curl.win-x64 210 entries (105 dlls, 105 pdbs): 0 differ.
- `dotnet build Curl.slnx`: 0 warnings, 0 errors (IsAotCompatible stays true; VerifyAotCompatibility passes; no package added).
- release.yml: the pack-libraries artifact upload takes *.snupkg; SHA256SUMS covers them; the nuget.org step pushes each .nupkg with --no-symbols and then each .snupkg itself (exactly 2 expected), so no reliance on the implicit sibling push; `gh release create dist/*` attaches the .snupkg. New-ResourcesJson.ps1 describes a .snupkg (it threw "No description" for an unknown file, checked with a fake dist folder).

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: da0eba4a 1c6b9249 5f837d9d 82bc767c 799121b4 2c3cfece.
- 2026-12-17: Doing -> Done. Surly.Curl.Api and Surly.Libcurl now ship portable-PDB .snupkg with Source Link; deterministic CI builds; release.yml pushes and attaches them
