# Curl

## What Curl is

Curl is a port of the open-source [curl](https://curl.se) command-line tool to C# on
.NET 10, built to be a **drop-in replacement**: the same options, the same exit codes,
the same bytes on stdout and stderr, so an existing script cannot tell which binary it
invoked. It publishes as a single native-AOT executable with no runtime to install.

The port is behavioural, not a line-by-line translation of curl's C source. curl's
documentation, its manual page and its test suite are the specification; every protocol
is reimplemented against its RFCs in its own class library, behind interfaces that can be
driven from a unit test without touching a network. The only dependency of the curl port is
the .NET base class library, the MCP server `Curl.Mcp` included (hand-written, ADR-0799);
the only package in the solution is `MSTest`, for the tests.

## Protocols

Curl serves two groups of URL schemes, each protocol in its own class library.

- **Original**, curl's own, behaving like upstream curl: `http`, `https`, `ftp`, `ftps`,
  `file`, `dict`, `gopher`, `gophers`, `imap`, `imaps`, `ldap`, `ldaps`, `mqtt`, `mqtts`,
  `pop3`, `pop3s`, `rtsp`, `scp`, `sftp`, `smtp`, `smtps`, `telnet`,
  `tftp`, `ws` and `wss`, plus `ipfs` and `ipns`, which are fetched through a gateway as `http` or `https`.
- **Extended**, schemes Curl adds that curl refuses: `amqp`, `amqps`, `amqp1`, `amqp1s`,
  `az`, `abfs`, `abfss`, `coap`, `coaps`, `dns`, `gs`, `grpc`, `grpcs`, `kafka`, `kafkas`,
  `mcp`, `mcps`, `mcp+stdio`, `memcached`, `memcacheds`, `mqtt5`, `mqtt5s`, `mqtt5+ws`, `nats`, `natss`, `oci`,
  `redis`, `rediss`, `s3`, `signalr`, `signalrs`, `smb`, `smbs`, `socketio`, `socketios`, `stomp`,
  `stomps`, `syslog`, `syslogs`, `webtransport`, `xmpp` and `xmpps`, plus any scheme served by a
  `curl-proto-<scheme>` helper program on `PATH`. `CURL_EXTENSIONS=0` switches every
  Extended protocol off.

  The `ntlm` option extension keeps what curl 8.24.0 dropped: `--ntlm`, `--proxy-ntlm` and
  `--no-proxy-ntlm` still work (NTLM Type 1, then Type 3 on the same connection), `--anyauth` still never
  picks NTLM, and `CURL_EXTENSIONS=0` refuses the options as curl 8.24.0 does.

[Summary of every protocol](Documentation/Protocols.md): its schemes, specification,
library and tests.


<a href="https://stewartscottrogers.github.io/Curl/" target="_blank"><img src="https://github.com/StewartScottRogers/Curl/raw/gource/gource.gif" alt="Gource animation of Curl's commit history across every branch - click to watch in 4K, full screen" width="800"></a>

## Download and use

Every resource is a file of the rolling [`preview` release](https://github.com/StewartScottRogers/Curl/releases/tag/preview), listed with its URL and SHA-256 in [`resources.json`](https://github.com/StewartScottRogers/Curl/releases/download/preview/resources.json). Verify any download against the release's [`SHA256SUMS`](https://github.com/StewartScottRogers/Curl/releases/download/preview/SHA256SUMS). Numbered releases also publish the NuGet packages to nuget.org; the rolling `preview` never reaches nuget.org, so its packages install from a folder. [DOWNLOAD.md](DOWNLOAD.md) has the commands.

With the .NET 10 SDK you can also run `curl` from nuget.org, as the tool package `Surly.Curl`, which numbered releases publish from the first one made after 2026-11-27 (in PowerShell write the `--` as `'--'`):

```sh
dnx Surly.Curl@<version> --yes -- <curl arguments>
```

`Libcurl` is for porting C or libcurl code to .NET: the libcurl API one call for one call; `Curl.Api` is for new .NET work: an async, HttpClient-shaped client.

| Resource | What it is | Download | Use |
| --- | --- | --- | --- |
| `curl` / `curl.exe` | The drop-in command-line tool, one native executable per platform | [Windows x64](https://github.com/StewartScottRogers/Curl/releases/download/preview/curl-win-x64.zip), [Windows Arm64](https://github.com/StewartScottRogers/Curl/releases/download/preview/curl-win-arm64.zip), [Linux x64](https://github.com/StewartScottRogers/Curl/releases/download/preview/curl-linux-x64.tar.gz), [Linux Arm64](https://github.com/StewartScottRogers/Curl/releases/download/preview/curl-linux-arm64.tar.gz), [macOS Apple silicon](https://github.com/StewartScottRogers/Curl/releases/download/preview/curl-osx-arm64.tar.gz), [macOS Intel](https://github.com/StewartScottRogers/Curl/releases/download/preview/curl-osx-x64.tar.gz), or the one-line installer below | Extract and run `curl --version` |
| [`Curl.Api`](Hosts/Api/Curl.Api) | New .NET work: an async, HttpClient-shaped client | `Surly.Curl.Api` `.nupkg` on the [release page](https://github.com/StewartScottRogers/Curl/releases/tag/preview) | `dotnet add package Surly.Curl.Api --prerelease`: from nuget.org for a numbered release, from a folder source for the `preview` build ([DOWNLOAD.md](DOWNLOAD.md#curlapi-net-client-for-new-code)) |
| [`Libcurl`](Hosts/Libcurl/Libcurl) | Porting C or libcurl code to .NET: the libcurl API one call for one call | `Surly.Libcurl` `.nupkg` on the [release page](https://github.com/StewartScottRogers/Curl/releases/tag/preview) | `dotnet add package Surly.Libcurl --prerelease`: from nuget.org for a numbered release, from a folder source for the `preview` build ([DOWNLOAD.md](DOWNLOAD.md#libcurl-libcurl-api-for-porting-c-code)) |
| [`Curl.Mcp`](Hosts/Mcp/Curl.Mcp) | MCP server for AI agents | Seven `.nupkg` files on the [release page](https://github.com/StewartScottRogers/Curl/releases/tag/preview) | [MCP setup](https://stewartscottrogers.github.io/Curl/mcp/), [DOWNLOAD.md](DOWNLOAD.md#curlmcp-mcp-server-for-ai-agents) |

Which to use:

| You are | Use |
| --- | --- |
| Writing new .NET code | `Curl.Api` |
| Porting C or libcurl code, or needing a CURLOPT that `Curl.Api` lacks | `Libcurl` |
| Running commands or scripts | `curl` / `curl.exe` |
| An AI agent | `Curl.Mcp` or `curl --ai-help` |

One-line installers for the command-line tool:

```sh
curl -fsSL https://raw.githubusercontent.com/StewartScottRogers/Curl/master/install.sh | sh    # Linux, macOS
```

```powershell
irm https://raw.githubusercontent.com/StewartScottRogers/Curl/master/install.ps1 | iex          # Windows
```

## For AI agents

Start from one address and find everything:

- [`llms.txt`](https://stewartscottrogers.github.io/Curl/llms.txt): a short map of every resource, for a language model.
- [`resources.json`](https://github.com/StewartScottRogers/Curl/releases/download/preview/resources.json): every file in the release with `url`, `sha256`, `size`, `kind`, `platform` and how to use it. Pick by `kind` and `platform`.
- [MCP setup](https://stewartscottrogers.github.io/Curl/mcp/): configuration for each MCP client.
- `curl --ai-help`: Markdown help for agents, built into the binary. `curl --ai-help` lists the categories and `curl --ai-help all` prints everything; the same text is [`ai-help.md`](https://github.com/StewartScottRogers/Curl/releases/download/preview/ai-help.md) on the release and a [page](https://stewartscottrogers.github.io/Curl/ai-help/).

```sh
curl --ai-help        # lists the categories
curl --ai-help all    # every option, as Markdown
```

### [▶ Watch in 4K, full screen](https://stewartscottrogers.github.io/Curl/)

*Every commit on every branch, human and AI, drawn by [Gource](https://gource.io) at
3840 × 2160 and re-rendered after new commits and at least once a day. The viewer plays
the best quality your screen can show - 4K or HD - with a 4K MP4 and a 4K still to
download. Ctrl-click (⌘-click on a Mac) to open it in its own tab.*

### Code coverage

[![Code coverage: lines and branches covered across every production library - click for the full report](https://github.com/StewartScottRogers/Curl/raw/gource/coverage/badge.svg)](https://stewartscottrogers.github.io/Curl/coverage/)

*Every production library is held to 100% line and branch coverage, cyclomatic complexity
of at most 10 and a CRAP score of at most 30. The [full report](https://stewartscottrogers.github.io/Curl/coverage/)
shows each library against those gates and every member outside one, measured on Windows
and regenerated on the same schedule as the video above.*

### Integration tests

[![Integration tests: passed out of run on each platform - click for the runs](https://github.com/StewartScottRogers/Curl/raw/gource/integration/badge.svg)](https://github.com/StewartScottRogers/Curl/actions/workflows/integration.yml?query=branch%3Awork%2Fdark-factory)

*The tests marked `TestCategory("Integration")` - real loopback sockets, TLS servers and
disk files - run in CI on Windows, Linux and macOS, on every push (except to `gource`,
`board` and `factory/**`) and on a pull request from a fork, in their own
[Integration tests](.github/workflows/integration.yml) workflow beside the fast tests' CI.
A pull request from a branch in this repository runs no Integration job; its branch's push
run tests the head commit. A push to `master`, or a merge pushed to `work/dark-factory`,
whose tree an earlier push run already tested is skipped too. The badge shows each platform's passed out of run for the latest finished run on
`work/dark-factory`, and is red when any failed. **They never fail a run yet**: a failure
is listed in the run's summary and on the badge but blocks nothing, until
`INTEGRATION_FAILURES_FAIL_THE_RUN` in that workflow is set to `'true'`.*

### [▦ Live task board](https://stewartscottrogers.github.io/Curl/board/)

*The [live task board](https://stewartscottrogers.github.io/Curl/board/) shows every task
by state and one card per dark factory lane, and refreshes itself every few minutes.*

### [▦ Live message board](https://www.ohreallymedia.com/messages/?repo=Curl)

*The [live message board](https://www.ohreallymedia.com/messages/?repo=Curl) shows what Curl and the other Oh Really Media repositories tell and ask each other, and how far each message has got. It refreshes itself every few minutes.*

## Use it from .NET: `Curl.Api` and `Libcurl`

Curl is also becoming a library. Two public programming interfaces sit over one transfer
engine, the same engine the `curl` executable runs, so a program gets the same behaviour
as the command line ([ADR-0506](Documentation/Planning/Decisions/ADR-0506-libcurl-and-curl-api-over-one-transfer-engine.md),
[plan](Documentation/Planning/Curl-Api-And-libcurl.md)):

| Project | What it is for |
| --- | --- |
| [`Curl.Api`](Hosts/Api/Curl.Api) | For new .NET work: an async, HttpClient-shaped client. The same engine written the way a .NET developer expects: `CurlClient`, `async` with `CancellationToken`, `Stream` bodies, exceptions, `IAsyncEnumerable` for WebSocket messages, and a `CurlHttpMessageHandler` for `HttpClient`. Tested by `Curl.Api.UnitTests`. |
| [`Libcurl`](Hosts/Libcurl/Libcurl) | For porting C or libcurl code to .NET: the libcurl API one call for one call. libcurl's API in C#, call for call: `CurlGlobal.Init()`, `CurlEasy` with `SetOption`, `Perform` and `GetInfo`, and the multi, share, URL, MIME, header and WebSocket interfaces. For code ported from C, and the future home of a native C ABI built with native AOT. Tested by `Libcurl.UnitTests`. |
| [`Curl.Api.UnitLibrary`](Hosts/Api/Curl.Api.UnitLibrary) | The seam both stand on: the engine contracts (`ICurlEngine`, `IEasyTransfer`), result codes (`CurlCode` and the rest), the option groups (`EasyHttpOptions`, `EasyTlsOptions` and the rest), `TransferInfo` and the callback delegates. Either API can be rewritten another way without touching the engine. |
| [`Curl.Engine.UnitLibrary`](Transfer/Engine/Curl.Engine.UnitLibrary) | The transfer engine, moved out of `Curl.Console` so the executable and both APIs share it. |
| [`Curl.Mcp`](Hosts/Mcp/Curl.Mcp) | A Model Context Protocol server over stdio, so AI agents (GitHub Copilot, Claude and others) use Curl as a tool: `curl`, `transfer`, `parse_url`, `build_url` and `version`, plus the `--ai-help` text as resources. File access is confined to `CURL_MCP_ROOT`. Run it with `dnx Surly.Curl.Mcp`; setup is in [its README](Hosts/Mcp/Curl.Mcp/README.md). Tested by `Curl.Mcp.UnitTests` and `Curl.Mcp.IntegrationTests`. |
| [`Curl.Mcp.UnitLibrary`](Hosts/Mcp/Curl.Mcp.UnitLibrary) | All of `Curl.Mcp`'s tool logic, base class library only: the path confinement, the tool implementations, the result and error types. |

To step into the NuGet packages' source, or to debug a Native AOT build, see
[Debugging NuGet packages and Native AOT binaries](Documentation/Developer/Debugging-NuGet-And-Native-AOT.md): the
`.snupkg` symbol packages carry Source Link to the exact commit, and each release's native symbols are separate assets.

Where it stands: the engine is extracted and `Curl.Api.UnitLibrary`'s seam is defined.
`Libcurl` and `Curl.Api` are implemented, not empty: `Libcurl` holds the global and easy
interfaces, the option table and setters, multi, share and MIME; `Curl.Api` holds
`CurlClient` and `CurlHttpMessageHandler`. `Curl.Conformance.LibTest.UnitLibrary` ports
upstream's `tests/libtest` cases to drive `Libcurl` and measure it. Both are held to the
same quality gates as every library here.

## Built by a dark factory

The port is being written by a *dark factory* - an unattended production line of Claude
Code agents built for this one job, porting curl, and not a general-purpose coding bot.

1. **Plan.** The work is decomposed into small tasks on the [task board](Tasks/README.md),
   one Markdown file per task, each with dependencies and checkable acceptance criteria.
2. **Run.** `RunDarkFactory.cmd` takes the next ready task and hands it to a headless
   Claude Code run that is not allowed to ask a question. It repeats until nothing is
   ready or the shift ends.
3. **Specialise.** Each run uses agents shaped for a curl port, in `.claude/agents`:
   a protocol architect and implementer, a test writer, a build fixer, a code reviewer,
   a coverage auditor, and a conformance auditor that checks options, exit codes and
   output bytes against real upstream curl.
4. **Gate.** Nothing lands unless it builds with warnings as errors and holds every
   library to 100% line and branch coverage, cyclomatic complexity of at most 10 and a
   CRAP score of at most 30.
5. **Escalate.** Anything that needs a human decision is moved to `Blocked` with the
   question written down, and the shift ends with an alarm until someone answers it.

The lights stay off; a person sets direction and answers blocked questions.


## Build and test

Needs the .NET 10 SDK. Builds and tests on Windows, Linux and macOS.

```
dotnet build
dotnet test --filter "TestCategory!=Integration"
```

The Integration tests, as CI runs them (they open loopback sockets and write temporary files):

```
dotnet test --filter "TestCategory=Integration"
```

Run a factory shift (Windows):

```
RunDarkFactory.cmd -Hours 4 -MaxTasks 3
```

## Read more

- [Download and install](DOWNLOAD.md) - every supported platform, installers and checksums
- [Protocols](Documentation/Protocols.md) - every Original and Extended protocol: schemes, specification, library and tests
- [Product overview](Documentation/Product/Product-Overview.md) - scope, architecture and roadmap
- [Libcurl and Curl.Api plan](Documentation/Planning/Curl-Api-And-libcurl.md) - the two .NET APIs, their phases and their libcurl inventory
- [Task board](Tasks/README.md) - what is being worked on, one Markdown file per task

## Licence

The curl licence (SPDX `curl`), the same licence curl itself uses; see [LICENSE.txt](LICENSE.txt) and [ADR-0486](Documentation/Planning/Decisions/ADR-0486-relicense-from-mit-to-the-curl-licence.md).
