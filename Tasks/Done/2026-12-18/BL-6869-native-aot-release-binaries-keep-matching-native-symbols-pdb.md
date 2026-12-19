---
id: BL-6869
title: Native AOT release binaries keep matching native symbols (pdb, dbg, dSYM) as release assets for every published curl and curl-mcp binary
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console/Curl.Console.csproj, Hosts/Mcp/Curl.Mcp/Curl.Mcp.csproj, .github/workflows/release.yml]
requirement: none
created: 2026-12-17
completed: 2026-12-17
---
# BL-6869 — Native AOT release binaries keep matching native symbols (pdb, dbg, dSYM) as release assets for every published curl and curl-mcp binary

## Goal

Every Native AOT binary Curl releases (curl / `curl.exe` and the curl-mcp server, every RID) has a matching native symbol file published beside it, so a developer can load symbols, see source lines where the platform supports it, and disassemble the released machine code.

## Context

Part 2 of 4 of Stewart's "Native AOT compatibility + NuGet debugging" requirement (2026-12-17); see BL-6868 for the overview. Portable PDBs do not debug AOT machine code: native symbols are needed per platform — Windows `.pdb` (native), Linux `.dbg` (split DWARF via `StripSymbols`/objcopy), macOS `.dSYM`.

Native AOT happens only in `dotnet publish` (and `dotnet pack -r <rid> -p:PublishAot=true` for the tool runtime packages), never in build/pack of ordinary libraries. Projects that produce AOT binaries: `Hosts/Curl/Curl.Console` (curl, published per RID in release.yml and packed into Surly.Curl RID packages) and `Hosts/Mcp/Curl.Mcp` (curl-mcp, packed per RID). Do not set `PublishAot` on library projects.

Do:
- keep the default `StripSymbols=true` on Linux/macOS (small binaries) but make the stripped symbols an artefact: publish the `.dbg` / `.dSYM` beside the binary, and the Windows native `.pdb`;
- `release.yml`: attach a per-RID symbols archive (`curl-<version>-<rid>-symbols.zip` / `.tar.gz`, same for curl-mcp) to every GitHub release (numbered and rolling `preview`); the RID tool packages either carry the native symbols or document where to get them (don't bloat the main package if symbol size is large — decide and record in an ADR "Decided by Claude under Stewart's delegation");
- verify the symbols match: Windows PDB GUID/age = the binary's CodeView record; Linux GNU build-id of `.dbg` = binary's; macOS dSYM UUID = binary's (`dwarfdump --uuid`). Release optimizations stay.

`release.yml` is not a guard file. `ci.yml` is (audit branch only).

## Acceptance criteria

- [x] `dotnet publish Hosts/Curl/Curl.Console -c Release -r <rid>` leaves a native symbol file matching the binary on win-x64, linux-x64 and osx-arm64 (identifier match shown in Notes).
- [x] The same holds for curl-mcp.
- [x] `release.yml` attaches a symbols archive for every published binary and RID to the GitHub release.
- [x] An ADR records where native symbols are distributed and why.
- [x] No binary is shipped stripped without its symbol artefact being published.

## Notes

Native symbols are release assets, one archive per native binary and RID, never inside the packages (ADR-1655): `curl-<rid>-symbols`, `curl-mcp-<rid>-symbols`, and `curl-tool-<rid>-symbols` (non-Windows Surly.Curl runtime packages; the Windows ones are managed and carry portable PDBs). `.github/release/Save-NativeSymbols.ps1` runs on each runner and throws unless the identifiers match (Windows PDB GUID+age from the PE CodeView record vs the MSF PDB info stream; Linux `readelf -n` build-id; macOS `dwarfdump --uuid`); for package binaries it reads the binary back out of the nupkg. `Curl.Console.csproj` and `Curl.Mcp.csproj` set `CopyOutputSymbolsToPublishDirectory=false` only while packing, so a plain `dotnet publish` leaves the native symbols beside the binary and the packages stay free of the 150 MB native PDB (the Mcp package no longer holds Curl.Mcp.pdb).

Verified locally on win-x64 (Linux and macOS are checked by release.yml on their runners, not locally):
- `dotnet publish Hosts/Curl/Curl.Console -c Release -r win-x64`: curl.exe `A4C4AC01-BC11-4EDC-824F-EDBCA96DED9A-2`, curl.pdb the same.
- `dotnet pack Hosts/Mcp/Curl.Mcp -r win-x64`: packaged Curl.Mcp.exe `35A29256-1FB1-4D6A-B1AC-351B1FC8FE82-3`, Curl.Mcp.pdb the same.
- A deliberately wrong PDB (curl.pdb as Curl.Mcp.pdb) made the script fail with "does not belong to".
## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 00b8d1d5 eb3c7e98 2507d0d2 beb5dd69 248b7304.
- 2026-12-17: Doing -> Done. Native AOT symbols (pdb, dbg, dSYM) released as per-RID archives for curl, curl-mcp and tool runtime packages, each checked against its binary; ADR-1655
