# Debugging Surly packages and Native AOT binaries

Two different things get debugged, with different symbols and different tools. Never use one to stand in for the
other: a portable PDB says nothing about the machine code of a Native AOT binary.

| | Managed (JIT) | Native AOT |
| --- | --- | --- |
| What runs | IL, compiled by the JIT when the program runs | Machine code compiled when you `dotnet publish` |
| Symbols | Portable PDB with Source Link, in the `.snupkg` | Native symbols: `.pdb` (Windows), `.dbg` (Linux), `.dSYM` (macOS), a release asset |
| Checked by | `Validation/DebuggingChecks/Test-ManagedDebugging.ps1` (Test A) | `Validation/DebuggingChecks/Test-NativeAotDebugging.ps1` (Test B) |

Both scripts run in `release.yml` before anything is pushed to nuget.org, together with the AOT consumer check
(`Validation/AotConsumer/Test-AotConsumer.ps1`, BL-6870). A release that fails any of them does not ship.

## Debugging the NuGet packages (managed)

`Surly.Curl.Api` and `Surly.Libcurl` bundle Curl's libraries (104 and 35 assemblies). Each release pushes a
`.snupkg` beside each `.nupkg`, holding a portable PDB for every assembly, and the same `.snupkg` files are release
assets. Every PDB carries Source Link: it maps the sources to
`https://raw.githubusercontent.com/StewartScottRogers/Curl/<commit>/*`, where `<commit>` is the commit the package was
built from (also the `commit` of the nuspec's `<repository>` element). Packs and publishes on GitHub Actions are
deterministic (`ContinuousIntegrationBuild`, source paths mapped to `/_/`), so a PDB belongs to exactly one build. Plain
builds and test runs keep their real source paths, and test projects never map theirs, because tests find their files
through `[CallerFilePath]` (BL-6874).

Tool packages (`Surly.Curl`, `Surly.Curl.Mcp`) cannot have a `.snupkg` (NuGet error NU5017); the managed Windows
`Surly.Curl` runtime package carries its portable PDBs beside its assemblies.

### Visual Studio

1. Tools > Options > Debugging > General: turn off Just My Code; turn on Enable Source Link support.
2. Tools > Options > Debugging > Symbols: add the nuget.org symbol server
   `https://symbols.nuget.org/download/symbols` and tick it.
3. Start debugging, then Debug > Windows > Modules: `Curl.Api.dll` should show Symbols loaded. Set a breakpoint in a
   call such as `CurlClient.SendAsync` (F12 on it opens the downloaded source) and step with F11.
4. Disassembly: Debug > Windows > Disassembly (Ctrl+Alt+D) while stopped.

### Visual Studio Code (C# Dev Kit or the C# extension)

1. In `launch.json` set `"justMyCode": false`, `"requireExactSource": false` and
   `"symbolOptions": { "searchMicrosoftSymbolServer": false, "searchPaths": [], "moduleFilter": { "mode": "loadAllButExcluded", "excludedModules": [] } }`,
   and add `https://symbols.nuget.org/download/symbols` to the symbol servers of the extension's settings.
2. Set `"suppressJITOptimizations": true` while debugging the package, so locals are not optimised away.
3. Set a breakpoint, run, and step into Curl code: the debugger downloads the source from the Source Link URL.
4. Disassembly: open the Debug Console and use the Disassembly view of the debugger (right-click a frame > Open
   Disassembly View).

### Without a debugger: print the JIT's machine code

The release runtime prints the code the JIT makes for chosen methods. Test A does exactly this:

```
DOTNET_JitDisasm="Curl.Api.CurlClient:*"  DOTNET_JitStdOutFile=jit.txt  dotnet YourApp.dll
```

The class name needs its namespace. `DOTNET_JitDisasmSummary=1` lists every method the JIT compiled.

### What Test A checks

For each of the two library packages it fails unless: a `.snupkg` sits beside the `.nupkg`; every assembly has a PDB
at the same path; the PDB id equals the assembly's CodeView record; the PDB's Source Link JSON maps to
`raw.githubusercontent.com/StewartScottRogers/Curl/<commit>/*` with the nuspec's commit; the main assembly's PDB has
sequence points (what breakpoints and stepping bind to); and a normal JIT app built against the packed packages
makes the JIT print disassembly of Curl methods. With `-ResolveSourceUrl` it also needs the Source Link URL of a real
source file to answer 200, which holds only for a pushed commit. Run it:

```
pwsh Validation/DebuggingChecks/Test-ManagedDebugging.ps1 -ResolveSourceUrl
```

## Debugging Native AOT binaries

Publish with `dotnet publish -r <rid>` (`PublishAot` is on in the host projects and in the consumer). Native AOT
happens only in `publish`; `dotnet build` and `dotnet pack` of an ordinary library never compile native code, and
library projects never set `PublishAot`. The linker needs the platform's C toolchain: Visual Studio's C++ tools with
`C:\Program Files (x86)\Microsoft Visual Studio\Installer` on `PATH` on Windows, `clang` and `zlib1g-dev` on Linux,
Xcode command line tools on macOS.

Native symbols of the released binaries are release assets, not part of the packages (ADR-1655): `curl-<rid>-symbols`,
`curl-mcp-<rid>-symbols` and `curl-tool-<rid>-symbols`, `.zip` (the `.pdb`) on Windows and `.tar.gz` (the `.dbg` or
the `.dSYM`) elsewhere. `symbols-id.txt` in each names the binary and the identifier the release checked. Your own
`dotnet publish` leaves the symbols beside the binary: `<name>.pdb`, `<name>.dbg` or `<name>.dSYM`.

### Windows (x64, Arm64)

- Visual Studio: Debug > Attach to Process (or open the `.exe` as a project, Debug > Start Debugging), add the folder
  holding the `.pdb` under Tools > Options > Debugging > Symbols. Breakpoints bind by method name
  (Debug > New Breakpoint > Function Breakpoint, for example `Curl_Api_Curl_Api_CurlClient__Create`), and the
  Disassembly window shows the machine code. Source-level stepping needs the `.cs` files at the paths in the PDB
  (the build machine's paths; use Debug > Properties > Source file search path to point at a checkout of the same
  commit).
- WinDbg: `.sympath+ C:\path\to\symbols`, `.reload /f`, `bu Curl_Api_Curl_Api_CurlClient__Create_0`, `g`, `uf`/`u`
  to disassemble.
- Command line: `dumpbin /disasm app.exe` (from Visual Studio) prints every method with its PDB name.

### Linux (x64, Arm64)

```
gdb --args ./curl ...
(gdb) symbol-file curl.dbg          # or: objcopy --add-gnu-debuglink=curl.dbg curl
(gdb) break Curl_Api_Curl_Api_CurlClient__Create_0
(gdb) run
(gdb) disassemble
```

`readelf -n` shows the GNU build-id; gdb also finds the `.dbg` by build-id under `/usr/lib/debug/.build-id/`.
`objdump -d --start-address=<a> --stop-address=<a+size> curl` disassembles a method found in `readelf -sW curl.dbg`.

### macOS (Apple silicon, Intel)

```
lldb ./curl
(lldb) target symbols add curl.dSYM
(lldb) breakpoint set --name Curl_Api_Curl_Api_CurlClient__Create_0
(lldb) run
(lldb) disassemble --frame
```

`dwarfdump --uuid curl curl.dSYM` shows the UUIDs that must match; `otool -tV curl` prints the machine code.

### Source level

The DWARF symbols of Linux and macOS and the PDB of Windows carry line records for the managed source, so a native
debugger can show `.cs` lines where the files are found. Native Atomic Debugging of managed variables is limited:
locals and generic instantiations are often unavailable or optimised away, so expect machine-level stepping and
method-level breakpoints to be the reliable parts. Test B reports (information only) whether the Linux and macOS symbols
contain line records for `CurlClient.cs`.

### What Test B checks

Test B runs on the machine of the platform it tests. It runs the AOT consumer check (pack, publish with `PublishAot`
and failing on any warning, run the native binary with no .NET runtime); runs `Save-NativeSymbols.ps1`, which fails unless
the symbol file exists beside the binary and carries its identifier (Windows PDB GUID and age, Linux build-id, macOS
Mach-O UUID); then finds `Curl.Api.CurlClient.Create` through the symbols and disassembles it with the platform tool
(`dumpbin /disasm`, `objdump -d`, `otool -tV`), failing when there is no such symbol or no instruction.

```
pwsh Validation/DebuggingChecks/Test-NativeAotDebugging.ps1
```

## Supported platforms for native assets

Native binaries and symbol archives are built for win-x64, win-arm64, linux-x64, linux-arm64, osx-x64 and osx-arm64.
Linux binaries are built on Ubuntu 22.04 and need glibc 2.35 or newer; musl (Alpine) is not supported. Native AOT cannot
cross-compile, so every platform is built, tested and validated on a runner of its own operating system. The
automated Test B and the consumer check run on win-x64, linux-x64 and osx-arm64; the other runtimes share their
operating system's toolchain.

## Native AOT limits found

- No cross-compilation: a native binary is built on its own operating system and architecture.
- The Windows native PDB of `curl.exe` is about 155 MB; that is why symbols are separate release assets and not in the
  packages (ADR-1655). Linux and macOS binaries are stripped; without the `.dbg` or `.dSYM` only exported names exist.
- A `.snupkg` cannot be made for a .NET tool package (NU5017), so `Surly.Curl` and `Surly.Curl.Mcp` have none.
- Portable PDBs and Source Link do not apply to the machine code; native debuggers see method names mangled as
  `<assembly>_<namespace>_<type>__<method>_<n>`, with generics and lambdas mangled further.
- Locals and call stacks of managed frames are only partly shown by native debuggers; managed debugging
  (Test A) needs the JIT build, so reproduce logic problems with the managed package first.
- Reflection, dynamic code generation and unbounded dynamic loading are unavailable; Curl uses none, which is checked by
  publishing the consumer and failing on any IL2xxx or IL3xxx warning, or any other warning but one: on macOS,
  dsymutil's note that the runner's clang module cache (`*.pcm`) is missing, which describes the build machine, not
  the packages (BL-6874).
- A package is AOT compatible only if a `PublishAot` consumer builds with zero trim and AOT warnings; the consumer
  check does that on every release.
- Native debuggers cannot always step through `async` state machines line by line; set breakpoints in the method
  instead.

## Related

- `Documentation/Planning/Decisions/ADR-1655-native-symbols-of-native-aot-binaries-are-released-as-archives-beside-the-binaries-and-checked-against-them.md`
- `.github/release/Save-NativeSymbols.ps1`, `Validation/AotConsumer/Test-AotConsumer.ps1`
- DOWNLOAD.md, "Debug the native binaries"
