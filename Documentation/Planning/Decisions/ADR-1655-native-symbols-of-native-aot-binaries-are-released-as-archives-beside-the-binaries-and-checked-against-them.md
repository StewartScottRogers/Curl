# ADR-1655: Native symbols of native-AOT binaries are released as archives beside the binaries and checked against them

- Status: Accepted
- Date: 2026-12-17
- Task: BL-6869
- Decided by Claude under Stewart's delegation.

## Context

Portable PDBs (BL-6868) debug managed code only. A native-AOT binary (`curl`, `curl-mcp`) is machine code, so a debugger
needs the platform's native symbols: a Windows `.pdb`, a Linux `.dbg` (the debug sections `objcopy` splits off when
`StripSymbols` is on, its default), a macOS `.dSYM`. The native Windows `curl.pdb` is about 155 MB and the release
binaries are otherwise stripped, so putting the symbols inside the packages would multiply every download.
A .NET tool package cannot have a `.snupkg` either (NU5017).

## Decision

- Stripping and release optimisations stay as they are. Each native binary's symbols are an archive of their own on the
  GitHub release (numbered and rolling `preview`), named `<product>-<rid>-symbols.zip` (Windows, holding the `.pdb`) or
  `.tar.gz` (Linux `.dbg`, macOS `.dSYM`): `curl-<rid>-symbols` for the binary of the `curl-<rid>` archive,
  `curl-mcp-<rid>-symbols` for the native binary inside each `Surly.Curl.Mcp.<rid>` package, `curl-tool-<rid>-symbols`
  for the one inside each non-Windows `Surly.Curl.<rid>` package. The Windows `Surly.Curl` packages are managed and carry
  their portable PDBs (BL-6868). The archives are not in the NuGet packages and are not pushed to nuget.org.
- `.github/release/Save-NativeSymbols.ps1` runs on the runner that built the binary and fails the job unless the symbols
  carry the binary's own identifier: Windows, the CodeView GUID and age of the `.exe` equal those in the PDB info stream
  of the `.pdb`; Linux, the GNU build-id of the binary equals that of the `.dbg` (`readelf -n`); macOS, every Mach-O UUID
  of the binary is in the `.dSYM` (`dwarfdump --uuid`). For a package's binary it reads the binary back out of the
  `.nupkg`, so the proof is for what a user installs. A missing symbol file fails it too.
- The native symbols stay in the project's `bin/Release/net10.0/<rid>/native` folder when packing
  (`CopyOutputSymbolsToPublishDirectory` is false only while packing, in `Curl.Console.csproj`); a plain `dotnet publish`
  also leaves them beside the binary.
- `resources.json` lists each archive as kind `symbols`, and `SHA256SUMS` covers them.

## Consequences

Downloads stay small and a developer fetches symbols only when debugging. Every released native binary has a
release-asset symbol archive proved to match it, and a release that cannot show that does not happen.
