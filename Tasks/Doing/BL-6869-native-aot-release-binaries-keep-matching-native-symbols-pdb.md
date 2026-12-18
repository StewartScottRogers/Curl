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
completed:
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

- [ ] `dotnet publish Hosts/Curl/Curl.Console -c Release -r <rid>` leaves a native symbol file matching the binary on win-x64, linux-x64 and osx-arm64 (identifier match shown in Notes).
- [ ] The same holds for curl-mcp.
- [ ] `release.yml` attaches a symbols archive for every published binary and RID to the GitHub release.
- [ ] An ADR records where native symbols are distributed and why.
- [ ] No binary is shipped stripped without its symbol artefact being published.

## Notes

## Log

- 2026-12-17: Created.
- 2026-12-17: Backlog -> Doing. Criteria at claim: 00b8d1d5 eb3c7e98 2507d0d2 beb5dd69 248b7304.
