# Libcurl

A complete managed C# reimplementation of curl and libcurl for .NET 10: no native libcurl, native-AOT ready, and it behaves like curl 8.24.0. Install: `dotnet add package Surly.Libcurl`.

Libcurl is for porting C or libcurl code to .NET: the libcurl API one call for one call; Curl.Api is for new .NET work: an async, HttpClient-shaped client.

The libcurl-faithful programming interface to Curl (ADR-0506): the libcurl C API shaped for C#.
It is named `Libcurl`, without the `Curl.` prefix, to match upstream's library name; with
`Curl.Api`, `Curl.Config`, `Curl.Console` and `Curl.Mcp` it is a naming exception. The root namespace is `Libcurl`, and each
area below is a folder and a namespace (`Hosts/Libcurl/Libcurl/Global` is `Libcurl.Global`).

`Libcurl` does no transfers itself. Every handle wraps an engine interface from
`Curl.Engine.UnitLibrary` (`ICurlEngine` and the handles it creates), so the library can be tested
without a network and a caller can supply its own engine.

## Use

`CurlGlobal.Init` is `curl_global_init`. It returns a `CurlLibrary`, whose `DisposeAsync` is
`curl_global_cleanup`; the handles are created from it.

```csharp
using Curl.Api.Codes;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Options;

await using CurlLibrary library = CurlGlobal.Init();
using CurlEasy easy = library.EasyInit();
easy.SetOption(CurlOption.Url, "http://example.com/");
CurlCode code = easy.Perform();
```

`Init(ICurlEngine, flags)` takes an engine of the caller's choosing; without one a
`ManagedCurlEngine` is created. `InitMemory` also takes the `malloc`, `free`, `realloc`, `strdup`
and `calloc` callbacks of `curl_global_init_mem`.

`CurlOption` and `CurlInfo` names are curl's `CURLOPT_*` / `CURLINFO_*` name without the prefix and with
one capital per underscore-separated word, so `CURLOPT_WRITEFUNCTION` is `CurlOption.Writefunction`. Where
upstream runs several words together, the member's XML summary gives the word-cased form
(`Word-cased: WriteFunction`), so a text search for the name known from C finds it (ADR-1307).
`CurlOptions.ByName` still answers curl's own upper-case names.

## Which libcurl APIs it covers

| libcurl API | Folder | Main types |
| --- | --- | --- |
| global (`curl_global_*`) | `Global` | `CurlGlobal`, `CurlLibrary`, `CurlGlobalFlags`, `CurlSslSet`, the memory callback delegates |
| easy (`curl_easy_*`) | `Easy` | `CurlEasy` (`EasyInit`, `Perform`, `PerformAsync`, `SetOption`, `Reset`, `DupHandle`, `Pause`, `Send`, `Recv`) |
| easy options (`curl_easy_setopt`, `curl_easy_option_*`) | `Options`, `Callbacks` | `CurlOption`, `CurlOptions`, `EasyOptionDispatch` |
| easy info (`curl_easy_getinfo`) | `Info` | `CurlInfo`, `EasyInfoDispatch`, `EasyInfoReaders` |
| multi (`curl_multi_*`) | `Multi` | `CurlMulti`, `CurlMultiOption`, `CurlMessage`, the socket and timer callbacks |
| share (`curl_share_*`) | `Share` | `CurlShare`, `CurlShareOption` |
| url (`curl_url_*`) | `Url` | `CurlUrlHandle` |
| header (`curl_easy_header`, `curl_easy_nextheader`) | `Headers` | `CurlEasyHeaders` |
| mime and form (`curl_mime_*`, `curl_formadd`) | `Mime` | `CurlMime`, `CurlMimePart`, `CurlForm` |
| websocket (`curl_ws_*`) | `WebSocket` | `CurlEasyWebSocket` (`WebSocketSend`, `WebSocketSendAsync` and the receive side) |
| printf (`curl_mprintf` family) | `Misc/Printf` | `CurlPrintf` |
| version (`curl_version_info`) | `Misc/Version` | `CurlVersion`, `CurlVersionFeatures` |
| strings, dates, lists, error text | `Misc/Strings`, `Misc/DatesAndLists`, `Misc/ErrorText` | `CurlStrings` (`curl_easy_escape`), `CurlDate`, `CurlSlist`, `CurlErrorText` (`*_strerror`) |

## Porting from C

The package adds these implicit usings (`build/Surly.Libcurl.props`, ADR-1306), so `CurlCode`, `CurlWebSocketFlags`,
`RtspRequest` and the callback delegates need no `using` of their own:

- `Curl.Api.Callbacks`
- `Curl.Api.Codes`
- `Curl.Api.EngineContracts.WebSocket`
- `Curl.Api.Options.Protocols`

## Waiting for a WebSocket frame

`curl_ws_recv` answers `CurlCode.Again` when no frame is ready, as upstream does. A C program then waits on the socket
from `CURLINFO_ACTIVESOCKET` with `select` or `poll`; a .NET socket number is not something .NET can wait on, so
`WebSocketWaitAsync` is that wait: it completes when a receive has something to answer and receives nothing itself
(ADR-1308). Await it instead of sleeping:

```csharp
var buffer = new byte[4096];
while (true)
{
    var code = easy.WebSocketRecv(buffer, out var received, out var meta);
    if (code == CurlCode.Again)
    {
        await easy.WebSocketWaitAsync(cancellationToken);
        continue;
    }

    if (code != CurlCode.Ok)
    {
        break;
    }

    Console.WriteLine($"{received} bytes, flags {meta?.Flags}");
}
```

## Set the thread pool switch in your program

A transfer driven through a multi handle runs on thread-pool threads, and each callback it asks for runs inside your
next `curl_multi_perform` while the transfer's thread waits on a task. The .NET thread pool adds a thread for such a
wait at once only while the GC's memory load is below its high-memory threshold; above it, threads come only from the
pool's starvation check, about one every half second, so transfers can stall (BL-6299, ADR-1539). Curl's own hosts
(`curl`, `curl-mcp`) set the runtime switch that lifts that limit. Your program owns its runtime configuration, so set
it in your project file:

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage" Value="true" />
</ItemGroup>
```

The switch lands in your `.runtimeconfig.json`, and native AOT compiles it into the binary. A native-AOT program on
Windows uses the Windows thread pool by default, which the switch does not affect.

## Folder map

- `Global`: library initialisation and cleanup, and the allocation callbacks (`EasyAllocations`
  makes an `InitMemory` library's easy handles allocate through them).
- `Easy`: `CurlEasy` and its `CurlLibrary.EasyInit` part. `CurlLibrary` is `partial`: each handle
  area adds its public creating method (`EasyInit`, `MultiInit`, `ShareInit`, `UrlInit`,
  `MimeInit`) in its own folder.
- `Options`: the options table generated from curl 8.22.0's `easyoptions.c` and `curl.h`, and the
  `EasyOptionDispatch` that `SetOption` goes through. Each group (`Authentication`, `Behaviour`,
  `Http`, `Network`, `Protocols`, `Proxy`, `Tls`, `Transfer`) holds its setter rows in an
  `EasyOptionSetters` part.
- `Callbacks`: the callback options, one folder per area (`ReadWrite`, `Progress`, `Seek`,
  `Sockets`, `Phases`, `Wildcard`, `Hsts`, `Keys`), each an `EasyOptionSetters` part that keeps the
  namespace `Libcurl.Options`.
- `Info`: `CurlInfo` and the readers behind `getinfo` (`Longs`, `Strings`, `Times`).
- `Multi`: `Core`, `Settings`, `Sockets` and `Wait`, the parts of `CurlMulti`.
- `Share`, `Url`, `Headers`, `Mime`, `WebSocket`: one area each, as in the table above.
- `Misc`: `DatesAndLists`, `ErrorText`, `Printf`, `Strings` and `Version`.

## Quality gates and siblings

`Libcurl` is held to 100% line and branch coverage, cyclomatic complexity at most 10 per method
and a CRAP score at most 30, measured from the fast tests only. Its tests are in
`Libcurl.UnitTests`, in the same folders. It depends on [`Curl.Api.UnitLibrary`](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Api/Curl.Api.UnitLibrary/README.md) (result codes such as
`CurlCode`) and `Curl.Engine.UnitLibrary` (the engine it drives), and the conformance runner
`Curl.Conformance.UnitProgram.UnitLibrary` references it. Its .NET-idiomatic sibling over the same engine is [Curl.Api](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Api/Curl.Api/README.md). See `CLAUDE.md` in this folder for the rules each area follows, and the [Glossary](https://github.com/StewartScottRogers/Curl/blob/master/Documentation/Wiki/Glossary.md) for the terms.

## Get the package

Releases are on nuget.org: `dotnet add package Surly.Libcurl` adds the latest from there. The `preview` pre-release on GitHub is a test build of `master` and never reaches nuget.org. To use it, download `Surly.Libcurl.<version>.nupkg` (and check it against `SHA256SUMS`) from https://github.com/StewartScottRogers/Curl/releases/tag/preview into a folder, then add it from that folder with `dotnet add package Surly.Libcurl --prerelease --source <folder>`. The package bundles the Curl libraries it needs, so it restores nothing else.
