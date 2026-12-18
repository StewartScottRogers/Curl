---
id: BL-6739
title: Stop the Windows tool install of curl running part of a URL as a command
priority: High
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Curl/Curl.Console/Curl.Console.csproj, Hosts/Curl/Curl.Console/README.md, .github/workflows/release.yml, DOWNLOAD.md, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-13
completed: 2026-12-13
---
# BL-6739 — Stop the Windows tool install of curl running part of a URL as a command

## Goal

On Windows, `curl` installed with `dotnet tool install Surly.Curl` hands every argument to curl unchanged, so no part of a URL or of `-d` data is ever run as a command.

## Context

Found 2026-12-13 while auditing the Surly book's install path, with `Surly.Curl` 0.4.0-preview.22 (win-x64) on Windows 11 build 26300, .NET SDK 11.0.101. Same results in PowerShell 7.6.6 and Windows PowerShell 5.1.

Reproduce in PowerShell (`ver` is harmless; any command name would run):

```
dotnet tool install Surly.Curl --version 0.4.0-preview.22 --tool-path tools
tools\curl.cmd -sS -o NUL 'https://example.com/?a=1&ver'
```

| Argument | Expected | Got |
| --- | --- | --- |
| `https://example.com/?a=1&ver` | one request, no output | the request stops at `a=1`, then `ver` runs and prints the Windows version; exit 0 |
| `https://example.com/?a=1&b=2` | one request | `'b' is not recognized as an internal or external command`, exit 1 |
| `https://example.com/?a=%OS%` | sent as given | `%{url_effective}` is `https://example.com/?a=Windows_NT`: an environment variable leaks into the URL |
| `https://example.com/?a^b` | sent as given | `%{url_effective}` is `https://example.com/?ab` |
| `-d 'x=1&ver' https://example.com/` | one POST | exit 2 `no URL specified`, then cmd runs the rest of the line |

The packaged `curl.exe`, called directly with the first URL, answers 200 and runs nothing.

Why it matters: a script or an AI agent that passes a URL it was given to this `curl` runs whatever command follows the `&`. Ordinary query strings with two parameters break too, so it is also a failure of the drop-in promise.

Cause: the runtime packages are native AOT (ADR-1464), so their `DotnetToolSettings.xml` says `Runner="executable"`. For that runner the .NET SDK puts a batch file on PATH, `curl.cmd`, which runs `"...\curl.exe" %*`; cmd.exe parses the line again. `Surly.Surl.Console` 0.1.18 says `Runner="dotnet"`, and the SDK installs a real `surl.exe` for it.

Second effect of the batch file: Git Bash does not find `curl.cmd` as `curl`, so after the install `curl` there is still the system's curl, with no message.

Start at `Hosts/Curl/Curl.Console/Curl.Console.csproj` (the `PackAsTool` block) and the `pack-tool` job of `.github/workflows/release.yml`.

## Acceptance criteria

- [x] After `dotnet tool install Surly.Curl --tool-path <dir>` from the packed packages on win-x64, `<dir>` holds `curl.exe` and no `curl.cmd`.
- [x] Run from PowerShell against a loopback server, that `curl` sends the five arguments in the table exactly as given, and no text after `&` is run as a command.
- [x] In Git Bash with `<dir>` first on PATH, `command -v curl` names the file in `<dir>`.
- [x] `release.yml` checks the first two on Windows after packing and fails the release when either does not hold.
- [x] The linux and osx runtime packages are still native AOT.
- [x] A decision record that amends ADR-1464 says how the Windows tool is packed and what it costs in start-up time and package size; `DOWNLOAD.md` and `Hosts/Curl/Curl.Console/README.md` agree with it.

## Notes

- Suggested fix, not tried: pack win-x64 and win-arm64 as framework-dependent tools (`Runner="dotnet"`), which should give `curl.exe` the way Surl's package gives `surl.exe`. The GitHub release archives can stay native AOT. The cost is a slower start and needing the .NET runtime, which a `dotnet tool` user has.
- Quoting inside curl cannot fix it: cmd.exe has run the text before curl sees its arguments.
- Until it ships, the safe choices on Windows are the `curl.exe` of the GitHub release archive, or `curl-mcp`, whose arguments arrive as JSON and not on a command line.
- `dnx Surly.Curl@0.4.0-preview.22 --yes -- ...` with the same URL did not run `ver` from PowerShell 7.6.6. Whether the request arrived whole was not checked, nor was `dnx` from cmd.exe.
- `Surly.Curl.Mcp` is also installed as a batch file, `curl-mcp.cmd`. Its tool arguments are not exposed this way; file a separate task if the decision should cover it.
- The repository is public and this is not fixed in any release: consider when to push this file.

## Log

- 2026-12-13: Created.
- 2026-12-13: Backlog -> Doing. Criteria at claim: d3f18d3d fc2473db 8a351ff5 29353cb5 38f19179 6bd6c2c4.
- 2026-12-13: Doing -> Done. PR #493 merged at bc6e023b21; released in v0.4.0-preview.23. The release installs the packed tool on win-x64 and win-arm64 and all five arguments arrive unchanged; the install from nuget.org was rechecked with the original URL. ADR-1637.
