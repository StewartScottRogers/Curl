---
id: BL-6188
title: Curl reports itself as curl 8.23.0 in -V, the User-Agent, write-out, DICT, libcurl and --ai-help
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Curl.Cli.UnitLibrary, Curl.Cli.UnitTests, Curl.Output.UnitLibrary, Curl.Output.UnitTests, Curl.Networking.UnitLibrary, Curl.Networking.UnitTests, Curl.Api.UnitLibrary, Curl.Api.UnitTests, Libcurl.UnitTests, Curl.Console.UnitTests, Curl.Config.UnitTests, Curl.Engine.UnitTests, Curl.Cookies.UnitTests, Curl.Authentication.UnitTests, Curl.Http3.UnitTests, Curl.Conformance.UnitLibrary, Curl.Conformance.UnitTests, Curl.Conformance.Differential.UnitTests, Curl.Conformance.Differential.IntegrationTests, Curl.Conformance.Extended.UnitTests, Curl.Conformance.Http2Server.UnitTests, Curl.Conformance.Http3Server.UnitTests, Curl.Conformance.LibTest.UnitTests, Curl.Original.Protocol.Http.UnitLibrary, Curl.Original.Protocol.Http.UnitTests, Curl.Original.Protocol.Rtsp.UnitLibrary, Curl.Original.Protocol.Rtsp.UnitTests, Curl.Original.Protocol.Ws.UnitLibrary, Curl.Original.Protocol.Ws.UnitTests, Curl.Original.Protocol.Dict.UnitLibrary, Curl.Original.Protocol.Dict.UnitTests, Curl.Original.Protocol.Tftp.UnitLibrary, Curl.Original.Protocol.Tftp.UnitTests, Curl.Original.Protocol.Ftp.UnitTests, Curl.Extension.Har.UnitLibrary, Curl.Extended.Protocol.Grpc.UnitLibrary, Curl.Extended.Protocol.Grpc.UnitTests, Curl.Extended.Protocol.WebTransport.UnitLibrary, Curl.Extended.Protocol.WebTransport.UnitTests, Curl.Extended.Protocol.SignalR.UnitLibrary, Curl.Extended.Protocol.SignalR.UnitTests, Curl.Extended.Protocol.McpClient.UnitLibrary, Curl.Extended.Protocol.McpClient.UnitTests, Curl.Extended.Protocol.SocketIo.UnitLibrary, Curl.Extended.Protocol.SocketIo.UnitTests, Curl.Extended.Protocol.Mqtt5.UnitLibrary, Record-CurlExchange.ps1]
requirement: none
created: 2026-12-02
completed:
---
# BL-6188 — Curl reports itself as curl 8.23.0 in -V, the User-Agent, write-out, DICT, libcurl and --ai-help

## Goal

Every version string Curl prints or sends says 8.23.0 wherever curl 8.23.0 does, measured from the
8.23.0 reference before it is pinned.

## Context

ADR-1528, step 3.1: retarget to curl 8.23.0. It repeats ADR-0479's BL-2127 one version on. The
machine's reference curl is already 8.23.0. It printed this on 2026-12-02:

```
curl 8.23.0 (Windows) libcurl/8.23.0 Schannel zlib/1.3.2 WinIDN WinLDAP
Release-Date: 2026-10-14
Protocols: dict file ftp ftps gopher gophers http https imap imaps ipfs ipns ldap ldaps mqtt mqtts pop3 pop3s smtp smtps telnet tftp ws wss
Features: alt-svc AsynchDNS HSTS HTTPS-proxy IDN IPv6 Kerberos Largefile libz SPNEGO SSL SSPI threadsafe Unicode UnixSockets
```

`-w '%{curl_version}'` gives `libcurl/8.23.0 Schannel zlib/1.3.2 WinIDN WinLDAP`.

The literals to move:

- `CurlVersionText` (`-V`, three platform variants) and `ManagedCurlVersion`
- the default User-Agent (`curl/8.22.0`, through a proxy tunnel too)
- `TransferWriteOutVariables`
- `DictRequest.ClientLine`
- `--ai-help`
- `CurlVersionInfo` (`Version` `8.23.0`, `VersionNumber` `0x081700`) in `Curl.Api.UnitLibrary`
- `UpstreamCaseRunner.CurlVersion`, which upstream cases expand as `%VERSION`, so it moves in
  the same commit
- one literal each in the extension libraries named in `touches`

`git grep -n "8\.22\.0\|0x081600" -- "*.cs"` filtered to non-comment lines spans the projects
in `touches`. Most of those hits are `User-Agent: curl/8.22.0` in tests. Prefer the shared
version constant the tests already read, where one exists, over editing literals.

Leave `smb` and `smbs` in the `-V` Protocols line here: BL-6189 takes them out. Comments and
ADRs that say "as curl 8.22.0 does" record a measurement and stay (ADR-1528 decision 4).
Update `Record-CurlExchange.ps1`'s help to name 8.23.0.

## Acceptance criteria

- [ ] `curl -V` on Windows prints the first two lines the 8.23.0 Schannel reference prints (quoted in Context), and the Linux and macOS variants say 8.23.0.
- [ ] A default request's `User-Agent` is `curl/8.23.0`, through a proxy tunnel too, and `--libcurl` output names it.
- [ ] `-w '%{curl_version}'` says `libcurl/8.23.0 ...` as the reference prints it, and a DICT request sends `CLIENT libcurl 8.23.0`.
- [ ] `--ai-help` says this curl is curl 8.23.0.
- [ ] `CurlVersionInfo` defaults to `8.23.0` and `0x081700`, and `UpstreamCaseRunner.CurlVersion` is `8.23.0`.
- [ ] No non-comment C# line outside measurement fixtures names 8.22.0 as Curl's own version.
- [ ] `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-02: Created.
- 2026-12-02: Backlog -> Doing. Criteria at claim: 1e591d26 3dde0e4a aa92e00e 781fb8e8 f1c3c974 e2a89da0 44447f62.
