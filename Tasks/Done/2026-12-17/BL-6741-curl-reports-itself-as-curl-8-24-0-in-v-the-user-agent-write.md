---
id: BL-6741
title: Curl reports itself as curl 8.24.0 in -V, the User-Agent, write-out, DICT, libcurl and --ai-help
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary, CommandLine/Cli/Curl.Cli.UnitTests, CommandLine/Config/Curl.Config.UnitTests, CommandLine/Output/Curl.Output.UnitLibrary, CommandLine/Output/Curl.Output.UnitTests, Conformance/Differential/Curl.Conformance.Differential.IntegrationTests, Conformance/Differential/Curl.Conformance.Differential.UnitTests, Conformance/Extended/Curl.Conformance.Extended.UnitTests, Conformance/Harness/Curl.Conformance.UnitLibrary, Conformance/Harness/Curl.Conformance.UnitTests, Conformance/Http2Server/Curl.Conformance.Http2Server.UnitTests, Conformance/Http3Server/Curl.Conformance.Http3Server.UnitTests, Conformance/LibTest/Curl.Conformance.LibTest.UnitTests, Extended/Features/Har/Curl.Extension.Har.UnitLibrary, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitLibrary, Extended/Protocols/Grpc/Curl.Extended.Protocol.Grpc.UnitTests, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitLibrary, Extended/Protocols/McpClient/Curl.Extended.Protocol.McpClient.UnitTests, Extended/Protocols/Mqtt5/Curl.Extended.Protocol.Mqtt5.UnitLibrary, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitLibrary, Extended/Protocols/SignalR/Curl.Extended.Protocol.SignalR.UnitTests, Extended/Protocols/Smb/Curl.Extended.Protocol.Smb.UnitLibrary, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitLibrary, Extended/Protocols/SocketIo/Curl.Extended.Protocol.SocketIo.UnitTests, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitLibrary, Extended/Protocols/WebTransport/Curl.Extended.Protocol.WebTransport.UnitTests, Hosts/Api/Curl.Api.UnitLibrary, Hosts/Api/Curl.Api.UnitTests, Hosts/Curl/Curl.Console.UnitTests, Hosts/Libcurl/Libcurl.UnitTests, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary, Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitTests, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitLibrary, Original/Protocols/Tftp/Curl.Original.Protocol.Tftp.UnitTests, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitLibrary, Original/Protocols/Ws/Curl.Original.Protocol.Ws.UnitTests, Security/Authentication/Curl.Authentication.UnitTests, Transfer/Cookies/Curl.Cookies.UnitTests, Transfer/Engine/Curl.Engine.UnitTests, Transfer/Networking/Curl.Networking.UnitLibrary, Transfer/Networking/Curl.Networking.UnitTests, Wire/Http3/Curl.Http3.UnitTests, Record-CurlExchange.ps1]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6741 — Curl reports itself as curl 8.24.0 in -V, the User-Agent, write-out, DICT, libcurl and --ai-help


## Goal

Every version string Curl prints or sends says 8.24.0 wherever curl 8.24.0 does.

## Context

ADR-1641, step 3.1: retarget to curl 8.24.0 (tag `curl-8_24_0`, released 2026-12-09). It repeats
BL-6188 one version on; read that task's Notes first (`Tasks/Done/2026-12-02/`).

The literals to move are `8.23.0` and `0x081700`, in:

- `CurlVersionText` (`-V`, three platform variants) and `ManagedCurlVersion`
- the default User-Agent (`curl/8.23.0`, through a proxy tunnel too) and `--libcurl`'s output
- `TransferWriteOutVariables`, `DictRequest.ClientLine` and `--ai-help`
- `CurlVersionInfo` (`Version` `8.24.0`, `VersionNumber` `0x081800`) in `Curl.Api.UnitLibrary`
- `UpstreamCaseRunner.CurlVersion`, which upstream cases expand as `%VERSION`
- one literal each in the extension libraries named in `touches`

`git grep -nE "8\.23\.0|0x081700" -- "*.cs"`, less comment lines, finds them all. Do not touch
`Gap/` (audit path). Comments and ADRs that say "as curl 8.23.0 does" record a measurement and
stay (ADR-1641 decision 5). So does `--ai-help`'s and the manual's text about what 8.23.0 changed.

The `Release-Date` of `-V` is 2026-12-09. Take the rest of the Windows `-V` lines from a real
8.24.0 Windows build if one is at hand: Git for Windows `v2.98.0-rc2.windows.1` ships one.
Otherwise change only the version and the date, and say so in Notes. Leave `NTLM` in the Features
line here: BL-6742 takes it out. Update `Record-CurlExchange.ps1`'s help to name 8.24.0.

## Acceptance criteria

- [x] `curl -V` says `curl 8.24.0` and `libcurl/8.24.0` in all three platform variants, with `Release-Date: 2026-12-09`.
- [x] A default request's `User-Agent` is `curl/8.24.0`, through a proxy tunnel too, and `--libcurl` output names it.
- [x] `-w '%{curl_version}'` starts `libcurl/8.24.0`, and a DICT request sends `CLIENT libcurl 8.24.0`.
- [x] `--ai-help` says this curl is curl 8.24.0.
- [x] `CurlVersionInfo` defaults to `8.24.0` and `0x081800`, and `UpstreamCaseRunner.CurlVersion` is `8.24.0`.
- [x] No non-comment C# line outside `Gap/` and measurement fixtures names 8.23.0 as Curl's own version.
- [x] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Moved 8.23.0 / 0x081700 to 8.24.0 / 0x081800 on every non-comment C# line that names Curl's own version (-V three variants, ManagedCurlVersion, User-Agent, --libcurl, write-out, DICT, --ai-help, CurlVersionInfo, UpstreamCaseRunner.CurlVersion, extension literals), the host csproj/README descriptions, the MCP golden files, hex-dump and QPACK fixtures, and Record-CurlExchange.ps1 (sample line; its help names no 8.23.0). Release-Date is 2026-12-09.
- No real 8.24.0 Windows build was at hand, so only the version and date changed; the other Windows -V lines (zlib/1.3.2 WinIDN WinLDAP, Features with NTLM) are unchanged and must be re-measured against Git for Windows v2.98.0-rc2.windows.1 (BL-6742 takes NTLM out).
- Left as measurements of 8.23.0: comments, "curl 8.23.0 reports ..." assertion messages, CurlAiHelpText line about -no-clobber, manual-page generator tests and test1013/1022 fixtures that use an arbitrary version, CurlManual.txt and the vendored CurlTestCases (BL-6191 data).
- test1705 (managen man page) taken off PassingUpstreamCases.txt: it reads the vendored curlver.h (8.23.0-DEV). The re-vendoring task must put 1705 back.
- Config tests: --vernum 081800, checkfor newer-than row is 8.25.0. Measure-CodeQuality not run: only string literals changed in production code.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 9889bd16 aa00d791 88609aae fd2a8b14 ba81dbd9 3caf7d6d 44447f62.
- 2026-12-16: Doing -> Done. Every version string says 8.24.0 (0x081800), Release-Date 2026-12-09; only version and date changed in -V
