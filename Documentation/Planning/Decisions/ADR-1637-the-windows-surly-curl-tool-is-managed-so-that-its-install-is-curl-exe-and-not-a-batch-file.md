# ADR-1637: The Windows Surly.Curl tool is managed, so that its install is curl.exe and not a batch file

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6739). Amends ADR-1464.

Date: 2026-12-13

## Context

ADR-1464 packed every `Surly.Curl` runtime package as native AOT. A tool package that holds an executable says `Runner="executable"` in its `DotnetToolSettings.xml`, and for that runner `dotnet tool install` on Windows puts a batch file on PATH, `curl.cmd`, which runs `curl.exe %*`. cmd.exe parses the line again, so the arguments are not the ones the caller gave:

- `https://example.com/?a=1&ver` stops at `a=1`, and then `ver` runs as a command. A script or an AI agent that passes on a URL it was given runs whatever follows the `&`.
- An ordinary query string with two parameters fails.
- `%OS%` becomes the variable's value, and `^` is dropped.

curl cannot prevent this: cmd.exe has run the text before curl sees its arguments. Git Bash also does not find `curl.cmd` as `curl`. Every version up to 0.4.0-preview.22 is affected.

For `Runner="dotnet"` the SDK puts a real executable on PATH, which starts the tool's DLL with the arguments as given.

## Decision

`dotnet pack Hosts/Curl/Curl.Console -r win-x64` and `-r win-arm64` make a managed, framework-dependent package. `Curl.Console.csproj` sets these only while packing for a `win-` runtime:

- `PublishAot=false`, `SelfContained=false` and `UseAppHost=false`. The last is needed: with an app host in the package the SDK still says `Runner="executable"`, managed or not.
- `PublishReadyToRun=true`, to shorten the start.
- `RollForward=Major`, so a machine whose only runtime is .NET 11 runs it.

The Linux and macOS runtime packages stay native AOT: there the SDK puts a link to the executable on PATH, not a script. `dotnet publish`, and so every GitHub release archive, stays native AOT on all platforms.

`release.yml` packs without `-p:PublishAot=true` for a runtime, because a command-line property overrides the project's. On Windows it then installs the packed tool with `.github/release/Test-WindowsToolInstall.ps1`, which fails the release when the install is `curl.cmd` or when any of five arguments cmd.exe would change reaches a loopback server altered.

## Consequences

Measured on win-x64 (Windows 11, .NET 10.0.16, median of 15 runs):

| | Native AOT | Managed |
| --- | --- | --- |
| `curl --version` | 21 ms | 139 ms |
| A small loopback HTTP GET | 35 ms | 300 ms |
| `Surly.Curl.win-x64` package | 15.5 MB | 13.0 MB |

- The Windows tool needs a .NET runtime, 10 or newer. Anyone who runs `dotnet tool install` has one.
- A script that starts curl many times on Windows should use the native `curl.exe` of the GitHub release archive.
- The managed tool passed 734 of 740 cases of 80 Surly book recipes and the native `curl.exe` 716, run the same way. The recipes the managed tool failed also failed with the native one.
- `Surly.Curl.Mcp` is still installed as `curl-mcp.cmd`. Its tool arguments arrive as JSON on standard input, never on a command line, so they are not exposed.
- The published versions up to 0.4.0-preview.22 keep the flaw; `DOWNLOAD.md` and the package's README say so.
