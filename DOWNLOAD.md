# Download and install

Curl ships as one native executable per platform, named `curl` (`curl.exe` on Windows),
with no .NET runtime to install. Every package is built by the
[Release workflow](.github/workflows/release.yml) and attached to a
[GitHub release](https://github.com/StewartScottRogers/Curl/releases) with a
`SHA256SUMS` file.

> **Status:** the port is still in progress. The binary parses curl's options, runs
> transfers and returns curl's exit codes, but it does not yet match upstream curl
> everywhere (see the [gap dashboard](https://stewartscottrogers.github.io/Curl/gaps/)).
> Keep your system curl on PATH ahead of it until you have checked your scripts against it.

## Supported platforms

Current version: **[the latest release](https://github.com/StewartScottRogers/Curl/releases/latest)**; these links always give its files.

| Platform | Processor | Package |
| --- | --- | --- |
| Windows | x64 | [curl-win-x64.zip](https://github.com/StewartScottRogers/Curl/releases/latest/download/curl-win-x64.zip) |
| Windows | Arm64 | [curl-win-arm64.zip](https://github.com/StewartScottRogers/Curl/releases/latest/download/curl-win-arm64.zip) |
| Linux | x64 | [curl-linux-x64.tar.gz](https://github.com/StewartScottRogers/Curl/releases/latest/download/curl-linux-x64.tar.gz) |
| Linux | Arm64 | [curl-linux-arm64.tar.gz](https://github.com/StewartScottRogers/Curl/releases/latest/download/curl-linux-arm64.tar.gz) |
| macOS | Apple silicon | [curl-osx-arm64.tar.gz](https://github.com/StewartScottRogers/Curl/releases/latest/download/curl-osx-arm64.tar.gz) |
| macOS | Intel | [curl-osx-x64.tar.gz](https://github.com/StewartScottRogers/Curl/releases/latest/download/curl-osx-x64.tar.gz) |

Checksums: [SHA256SUMS](https://github.com/StewartScottRogers/Curl/releases/latest/download/SHA256SUMS).
Older versions are on the [releases page](https://github.com/StewartScottRogers/Curl/releases). The
[`preview` pre-release](https://github.com/StewartScottRogers/Curl/releases/tag/preview) there is a test build of
`master`, rebuilt on every merge; it is not a release.
Linux packages are built on Ubuntu 22.04 and need glibc 2.35 or newer (Ubuntu 22.04, Debian 12 and later). Alpine and other musl-based distributions are not supported yet. Windows and macOS versions follow the [.NET 10 supported OS list](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md).

## From nuget.org: curl as a .NET tool

With the .NET 10 SDK you can run the same `curl` from nuget.org, as the tool package
`Surly.Curl`. It is published by each numbered release's tag from the first one made after
2026-11-27; the `preview` test build never reaches nuget.org. To run it without installing it,
naming the version:

```sh
dnx Surly.Curl@<version> --yes -- <curl arguments>
```

In PowerShell write the separator as `'--'`: PowerShell takes a bare `--` for itself, and `dnx`
then reads curl's options as its own.

Or install it as the command `curl`:

```sh
dotnet tool install -g Surly.Curl
```

A global install can shadow the system curl on PATH, depending on the order of the directories in
PATH; `dnx` installs nothing on PATH. The tool package picks the package for your platform
(the six in the table above): native on Linux and macOS, managed on Windows, where a small transfer
takes about 0.3 seconds against 0.04 for the native `curl.exe` above (ADR-1637). On Windows, do not use versions
up to 0.4.0-preview.22 of this tool with URLs you do not trust: their install is a batch file,
`curl.cmd`, and the text after an `&` in a URL runs as a command. See [Hosts/Curl/Curl.Console/README.md](Hosts/Curl/Curl.Console/README.md).

## Curl.Api: .NET client for new code

Libcurl is for porting C or libcurl code to .NET: the libcurl API one call for one call; Curl.Api is for new .NET work: an async, HttpClient-shaped client.

Curl.Api is the async, `HttpClient`-shaped client ([Hosts/Api/Curl.Api/README.md](Hosts/Api/Curl.Api/README.md)). Its `Surly.Curl.Api.<version>.nupkg` is attached to each release, at the release's version; releases also push it to nuget.org, from where `dotnet add package Surly.Curl.Api` adds it. To use the `preview` test build, which never reaches nuget.org, download it from the [release page](https://github.com/StewartScottRogers/Curl/releases/tag/preview) into a folder and use the folder as a package source. The package is platform-neutral, so there is one file for every platform.

```sh
dotnet add package Surly.Curl.Api --prerelease --source ./folder-with-the-nupkg
```

Verify the download first against the release's `SHA256SUMS` (the same file covers every platform's files):

- **Linux:** `sha256sum --check --ignore-missing SHA256SUMS`
- **macOS:** `shasum -a 256 --check --ignore-missing SHA256SUMS`
- **Windows (PowerShell):** `(Get-FileHash .\Surly.Curl.Api.<version>.nupkg).Hash` and compare it with the file's line in `SHA256SUMS`.

## Libcurl: libcurl API for porting C code

Libcurl is for porting C or libcurl code to .NET: the libcurl API one call for one call; Curl.Api is for new .NET work: an async, HttpClient-shaped client.

Libcurl is the libcurl API shaped for C#: `CurlGlobal.Init()`, `CurlEasy` with `SetOption` and `Perform` ([Hosts/Libcurl/Libcurl/README.md](Hosts/Libcurl/Libcurl/README.md)). Its `Surly.Libcurl.<version>.nupkg` is attached to each release and is platform-neutral; releases also push it to nuget.org, from where `dotnet add package Surly.Libcurl` adds it. Use the `preview` test build from a folder the same way (its version is a pre-release, hence `--prerelease`).

```sh
dotnet add package Surly.Libcurl --prerelease --source ./folder-with-the-nupkg
```

Verify it against `SHA256SUMS` with the same commands as for Curl.Api above, on Linux, macOS and Windows.
## Curl.Mcp: MCP server for AI agents

Curl.Mcp runs Curl for AI agents over the Model Context Protocol (standard input and
output). Its seven NuGet packages are attached to each release, at the release's version.
Numbered releases also push them to nuget.org, from where `dnx Surly.Curl.Mcp@<version>` runs
the server; the `preview` test build never reaches nuget.org. See
[Hosts/Mcp/Curl.Mcp/README.md](Hosts/Mcp/Curl.Mcp/README.md) for the tools it offers.

| Package | What it is |
| --- | --- |
| [Surly.Curl.Mcp](https://github.com/StewartScottRogers/Curl/releases/latest) | The tool package (`curl-mcp`) with `.mcp/server.json` |
| [Surly.Curl.Mcp.win-x64](https://github.com/StewartScottRogers/Curl/releases/latest) | Windows x64 |
| [Surly.Curl.Mcp.win-arm64](https://github.com/StewartScottRogers/Curl/releases/latest) | Windows Arm64 |
| [Surly.Curl.Mcp.linux-x64](https://github.com/StewartScottRogers/Curl/releases/latest) | Linux x64 |
| [Surly.Curl.Mcp.linux-arm64](https://github.com/StewartScottRogers/Curl/releases/latest) | Linux Arm64 |
| [Surly.Curl.Mcp.osx-x64](https://github.com/StewartScottRogers/Curl/releases/latest) | macOS Intel |
| [Surly.Curl.Mcp.osx-arm64](https://github.com/StewartScottRogers/Curl/releases/latest) | macOS Apple silicon |

Each package's file name carries its release's version, so these link to the latest release's
page, where all seven are listed.

To run one without nuget.org, download all seven into one folder and install from it
(the tool package picks the matching `Surly.Curl.Mcp.<rid>` package from the same folder):

```sh
dotnet tool install --global --add-source ./folder-with-the-packages Surly.Curl.Mcp
CURL_MCP_ROOT="$HOME/curl-work" curl-mcp
```

`CURL_MCP_ROOT` is required: it is the directory every file curl reads or writes must lie
inside. `CURL_MCP_MAX_RESPONSE_BYTES` caps the output a tool returns (1048576 when unset).
Verify each download against the release's `SHA256SUMS`, which covers the `.nupkg` files too.

## Install with one command

The install scripts pick the right package for the machine, check its SHA-256, and put
the binary in a directory of its own so it never replaces the system curl by accident.

**Linux and macOS** - installs to `~/.curl-dotnet/bin`:

```sh
curl -fsSL https://raw.githubusercontent.com/StewartScottRogers/Curl/master/install.sh | sh
```

Both install the latest release. Pick a version or directory with `CURL_VERSION=vX.Y.Z` or `CURL_INSTALL_DIR=/usr/local/bin`
in front of `sh`.

**Windows (PowerShell)** - installs to `%LOCALAPPDATA%\Programs\curl-dotnet\bin`:

```powershell
irm https://raw.githubusercontent.com/StewartScottRogers/Curl/master/install.ps1 | iex
```

To pass options, download it first: `.\install.ps1 -Version vX.Y.Z -AddToPath`.

## Install by hand

### Windows

1. Download the `.zip` for your processor from the table above.
2. Right-click it, **Properties**, tick **Unblock**, **OK**.
3. Extract `curl.exe` to a folder of your choice, e.g. `C:\Tools\curl-dotnet`.
4. Run it by full path: `C:\Tools\curl-dotnet\curl.exe --version`.

### Linux

```sh
tar -xzf curl-linux-x64.tar.gz curl
sudo install -m 755 curl /usr/local/bin/curl-dotnet   # or keep the name curl in a directory of its own
```

### macOS

```sh
tar -xzf curl-osx-arm64.tar.gz curl
xattr -d com.apple.quarantine curl 2>/dev/null || true   # the binary is not notarised
mkdir -p ~/.curl-dotnet/bin && mv curl ~/.curl-dotnet/bin/
```

## Make it the drop-in replacement

The point of the port is that scripts calling `curl` cannot tell the difference, which
means putting this binary ahead of the system one on PATH.

- **Linux and macOS:** add `export PATH="$HOME/.curl-dotnet/bin:$PATH"` to `~/.bashrc`,
  `~/.zshrc` or your shell's profile.
- **Windows:** `C:\Windows\System32\curl.exe` is on the machine PATH, which Windows
  searches before the user PATH. Move the install directory above `%SystemRoot%\System32`
  in the *system* PATH (needs an administrator), or call the port by its full path.

Check which one runs with `command -v curl` (Linux, macOS) or `where.exe curl` (Windows).

## Uninstall

Delete the binary: `rm ~/.curl-dotnet/bin/curl`, or
`Remove-Item "$env:LOCALAPPDATA\Programs\curl-dotnet" -Recurse` on Windows, and remove
the PATH entry if you added one.

## Debug the native binaries

Each native binary is stripped, so its native symbols are separate assets of the same release, one archive per binary
and platform: `curl-<platform>-symbols`, `curl-mcp-<platform>-symbols` and `curl-tool-<platform>-symbols` (Windows `.zip`
holding the `.pdb`; Linux `.tar.gz` holding the `.dbg`; macOS `.tar.gz` holding the `.dSYM`). The release checks that
each carries its binary's identifier (PDB GUID and age, GNU build-id, Mach-O UUID), and `symbols-id.txt` in the archive
names it. Put the symbol file beside the binary, or point your debugger at it, to see source lines and disassemble the
released code. The full guide to debugging the NuGet packages (symbols, Source Link, stepping, disassembly) and Native
AOT binaries, with its limits, is [Documentation/Developer/Debugging-NuGet-And-Native-AOT.md](Documentation/Developer/Debugging-NuGet-And-Native-AOT.md).

## Build it yourself

With the .NET 10 SDK and the platform's native toolchain (Visual Studio's C++ workload
on Windows, `clang` and `zlib1g-dev` on Linux, Xcode command-line tools on macOS):

```sh
dotnet publish Hosts/Curl/Curl.Console -c Release -r linux-x64 -o publish
```

Replace `linux-x64` with any identifier from the table. Native AOT only builds for the
operating system it runs on.

## For AI agents: resources.json and ai-help.md

Every release (and every `preview` test build) also carries two
files that an agent can start from:

- `resources.json` at `https://github.com/StewartScottRogers/Curl/releases/latest/download/resources.json`
  lists every other file in the release. It is made from the files actually attached, and the
  release run fails if it disagrees with them.
- `ai-help.md` is the output of `curl --ai-help all` from that same build.

`resources.json` is UTF-8 JSON with `schema` (1), `name`, `version`, `commit`, `release` (the
release page URL) and `resources`, one entry per file with `name`, `kind`, `platform`, `file`,
`url`, `sha256`, `size` (bytes), `use` (one line on how to run or reference it) and `docs`.
`kind` is `cli` (a curl archive), `dotnet-tool` (a Surly.Curl package), `mcp-server` (a Curl.Mcp
package), `dotnet-library` (Curl.Api or Libcurl), `checksums` (`SHA256SUMS`) or `ai-help`; `platform` is a runtime identifier from
the table above or `any`. The generator, `.github/release/New-ResourcesJson.ps1`, documents the
same fields.
