---
id: BL-6189
title: Take smb and smbs out of curl's protocol set, as curl 8.23.0 dropped SMB
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-6188]
touches: [Curl.Cli.UnitLibrary/CommandLineProtocolSet.cs, Curl.Engine.UnitLibrary/EngineComposition.cs, Curl.Engine.UnitLibrary/ManagedCurlVersion.cs, Curl.Engine.UnitLibrary/Curl.Engine.UnitLibrary.csproj, Curl.Console/ToolConnectHeaderRule.cs, Curl.Console/Curl.Console.csproj, Libcurl, Curl.Api.UnitLibrary, Curl.Engine.UnitTests/Smb823RemovalTests.cs, Curl.Cli.UnitTests/Smb823ProtoTests.cs, Curl.Console.UnitTests/Smb823Tests.cs, Libcurl.UnitTests, Curl.Conformance.UnitTests/Curl.Conformance.UnitTests.csproj, Curl.Engine.UnitTests, Curl.Console.UnitTests]
requirement: none
created: 2026-12-02
completed: 2026-12-02
---
# BL-6189 — Take smb and smbs out of curl's protocol set, as curl 8.23.0 dropped SMB

## Goal

With extensions off, Curl answers `smb://`, `smbs://` and `--proto =smb` exactly as curl 8.23.0
does, which dropped SMB support.

## Context

This is ADR-1528 decision 2. curl 8.23.0's RELEASE-NOTES say "SMB: drop support", and
`docs/DEPRECATE.md` says "SMB support (removed in 8.23.0)". The 8.23.0 Schannel reference answered
these on 2026-12-02:

- `curl -sS smb://127.0.0.1:1/share/x` gives `curl: (1) Protocol "smb" not supported`, exit 1.
- `curl -sS --proto =smb http://127.0.0.1:1/` prints `curl: unrecognized protocol 'smb'`,
  `curl: option --proto: is badly used here`, `curl: try 'curl --help' for more information`,
  and exits 2.
- `-V`'s Protocols line has no `smb` or `smbs` (see BL-6188's Context).

Where curl's own protocol set names SMB today:

- `CommandLineProtocolSet.cs` (the `--proto` names)
- `ManagedCurlVersion.cs` (the `-V` list)
- `EngineComposition.cs` (the `LazyProtocolHandler(["smb", "smbs"], ...)` registration, and the
  project reference to `Curl.Original.Protocol.Smb` in `Curl.Engine.UnitLibrary.csproj` and
  `Curl.Console.csproj`)
- `ToolConnectHeaderRule.cs`
- Libcurl's and `Curl.Api.UnitLibrary`'s protocol lists. Check `curl_version_info`'s
  `protocols` there.

Measure `CURLPROTO_SMB` and `CURLPROTO_SMBS` against 8.23.0's `include/curl/curl.h` before
removing them. If the header keeps the bits, keep the constants.

Do not delete the SMB library. BL-6190 re-homes it as an extended protocol, after which
`smb://` works again by default, while `CURL_EXTENSIONS=0` keeps this task's answers. Each
check below is pinned with extensions off, so it still holds after BL-6190.

## Acceptance criteria

- [x] With `CURL_EXTENSIONS=0`, `curl smb://127.0.0.1:1/share/x` writes `curl: (1) Protocol "smb" not supported` and exits 1, and the same holds for `smbs`, pinned in `Curl.Console.UnitTests/Smb823Tests.cs`.
- [x] With `CURL_EXTENSIONS=0`, `--proto =smb` prints the three lines quoted in Context and exits 2, pinned in `Curl.Cli.UnitTests/Smb823ProtoTests.cs`.
- [x] `curl -V`'s Protocols line and Libcurl's `curl_version_info` protocol list name neither `smb` nor `smbs`.
- [x] `EngineComposition` registers no SMB handler, and neither `Curl.Engine.UnitLibrary` nor `Curl.Console` references `Curl.Original.Protocol.Smb.UnitLibrary`.
- [x] `--ai-help` no longer lists smb or smbs among curl's protocols.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Removed SMB from `CommandLineProtocolSet` (`--proto`, `--proto-default`), `ManagedCurlVersion`, `CurlVersionText` (-V), `EngineComposition`, `ToolConnectHeaderRule` and the SMB project references in Engine and Console. `Curl.Conformance.UnitTests` now references the SMB library directly (it got it transitively before), added to `touches` for that. `SchemeLibcurlNames` (unit1627) still knows smb and smbs, as upstream data 1627 is not re-measured for 8.23.0. `CurlManual.txt` is the measured manual bytes, left as is; `--ai-help` builds from option sections and names no SMB. `CURLPROTO_SMB` constants kept (ABI bit positions). CURL_EXTENSIONS=0 and default behave the same until BL-6190. Linux and macOS: tests are platform-neutral. Quality run for Curl.Cli.UnitLibrary: 0 failing.

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 83c027c6 7ba9dd65 8a0560c3 70363fdc a121c241 44447f62.
- 2026-12-02: Doing -> Done. SMB removed from curl's protocol set; build clean, fast tests green
