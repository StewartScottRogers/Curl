# Curl.Api

A complete managed C# reimplementation of curl and libcurl for .NET 10: no native libcurl, native-AOT ready, and it behaves like curl 8.24.0. Install: `dotnet add package Surly.Curl.Api`.

Libcurl is for porting C or libcurl code to .NET: the libcurl API one call for one call; Curl.Api is for new .NET work: an async, HttpClient-shaped client.

The .NET programming interface to Curl (ADR-0506): an async client over curl's engine, with
`HttpClient`-shaped ergonomics where they fit and curl's own options where they do not. It is
BCL only and native-AOT safe, and every member that waits takes a `CancellationToken`.

Every code block below is also a test in `Hosts/Api/Curl.Api.UnitTests/Readme` (run against a fake engine, so
nothing touches the network), and a second test fails if a block here differs from the tested
source or if a public type of `Curl.Api` is not named in this file. The samples assume these
`using` directives, and the later ones assume the `client` made in the first, a `cancellationToken`,
and a `destination` stream:

<!-- sample: usings -->
```csharp
using System.Net;
using Curl.Api;
using Curl.Api.Codes;
using Curl.Api.Errors;
using Curl.Api.Options.Authentication;
using Curl.Api.Options.Http;
```

## Create a client

`CurlClient` is the entry point. `CurlClient.Create()` builds one over a new managed engine that
the client owns and disposes; `CurlClientOptions` holds the defaults applied to every transfer
(`UserAgent`, `Timeout`, `ConnectTimeout`, `FetchFileTime` (`CURLOPT_FILETIME`: a `HEAD` on an FTP URL sends `MDTM`, an HTTP response reports `Last-Modified`, and `CurlResponse.Info.FileTime` holds the time), plus the option groups below, `MaxConnections` and
`MaxConnectionsPerHost` for concurrent transfers, and `Stores`). A value left unset is libcurl's
own default. Make one client and share it: it is built for concurrent use.

<!-- sample: create -->
```csharp
await using CurlClient client = CurlClient.Create(new CurlClientOptions
{
    UserAgent = "my-app/1.0",
    Timeout = TimeSpan.FromSeconds(30),
    ConnectTimeout = TimeSpan.FromSeconds(5),
});
```

## Send a request and stream the body

`CurlRequest` (method, URL, headers, optional body) is an immutable record; change one part with
`with`. `CurlClient.SendAsync` returns a `CurlResponse` once the body starts or the transfer ends,
so the headers are there while the body is still arriving. `CurlResponse.Body` is a stream you
read asynchronously (`ReadAsync`, `CopyToAsync`); dispose it when you are done, which aborts a
transfer that has not finished.

<!-- sample: send -->
```csharp
CurlRequest request = new(HttpMethod.Get, "https://example.com/data.bin");
CurlResponse response = await client.SendAsync(request, cancellationToken);

Console.WriteLine($"{response.StatusCode} {response.ReasonPhrase} over HTTP {response.Version}");
foreach (KeyValuePair<string, string> header in response.Headers)
{
    Console.WriteLine($"{header.Key}: {header.Value}");
}

await using Stream body = response.Body;
await body.CopyToAsync(destination, cancellationToken);
```

## The first request in a process

`CurlClient.Create()` takes about 20 ms: it builds no protocol handler. The first `SendAsync` in a fresh process does the one-time work: it loads the engine's and the extensions' assemblies and JIT-compiles the transfer path. Measured on Windows 11 (Release build, loopback `http://` and `https://example.com/`, second request in the same process for comparison):

| Request | First | Second |
| --- | --- | --- |
| `http://127.0.0.1` | about 0.5 s | about 40 ms |
| `https://` (adds the HTTP/2 library, TLS set-up and DNS) | about 0.7 to 0.9 s | about 75 ms |

The first run after a rebuild, or on a machine that scans freshly written DLLs, can take several seconds more, because each assembly is read from a cold disk cache and scanned on first load. A recipe with a short timeout should make one untimed warm-up request first, or set `CURL_EXTENSIONS=0` to skip loading the extension libraries (the first plain-HTTP request then takes about 0.3 s).

## Set options

A request carries its headers, a body and optional option groups that override the client's: the
transport groups `CurlNetworkOptions`, `CurlTlsOptions` (with `CurlTlsPeerOptions`) and
`CurlProxyOptions`, and the protocol groups `CurlHttpOptions`, `CurlAuthenticationOptions`,
`CurlFtpOptions`, `CurlSshOptions`, `CurlMailOptions`, `CurlTftpOptions`, `CurlTelnetOptions` and
`CurlRtspOptions`. A group set on a request replaces the client's whole group. Each value is
checked as it is set. Choose HTTP authentication methods (Digest, for a plain-HTTP server that refuses
Basic) with `HttpAuthenticationMethods` from `Curl.Api.Options.Authentication`.

For FTP, `CurlFtpOptions.ResumeFrom` is curl's `-C`: a download of `N` sends `REST N` and returns the file
from byte `N`, and an upload continues from `N` (`-1` appends at the end of the remote file); `ListOnly`
is `-l`, a names-only listing (`NLST`). Neither needs `REST` in `PreQuote` (ADR-1325). Both apply to every
protocol, not only FTP, as `curl -C` and `-l` do: an HTTP request on a client whose `ResumeFrom` is set sends
`Range: bytes=N-`, and `ListOnly` reaches SFTP and SCP. A request's `Ftp` record replaces the client's whole, so
`ResumeFrom` is 0 again when a request sets only another member. `-1` on a download is no resume (ADR-1328).

Curl's extensions have typed records of their own. `CurlRequest.Dns` takes a `CurlDnsOptions`: `Json = true`
is `--dns-json` and `Transport = "tcp"` is `--dns-transport tcp`, for a `dns://` request. They work only while
extensions are on; with `CURL_EXTENSIONS=0` the request fails with `CurlCode.UnknownOption`, as the `curl`
tool refuses an unknown option (ADR-1319).

Every other extension option - each one `curl --extended-help` lists, `--graphql`, `--checksum`, `--npipe`,
`--sse` and the rest - goes in `CurlRequest.ExtensionOptions`, a list of option name and value pairs (ADR-1625).
A name is the option's long name, with or without its `--`; a flag's value is `null`. `CurlClient.Create`
switches on the extensions' transfer, connection, resolver and certificate check hooks for them, as the `curl`
tool does. They are refused as the command line refuses them, with `CurlCode.FailedInit` (the tool's exit 2) and
the text the tool prints after `curl: `: `option --name: is unknown` (every name while `CURL_EXTENSIONS=0`),
`option --name: requires parameter`, and options the extensions refuse together, such as `--npipe` beside
`--vm-socket` or `UnixSocketPath`.

```csharp
CurlRequest request = new(HttpMethod.Post, "https://example.com/graphql")
{
    ExtensionOptions = [new("graphql", "{ hello }"), new("checksum", "sha256:" + expectedHex)],
};
CurlResponse response = await client.SendAsync(request, cancellationToken);
```

`ratelimit-pace` paces the client, not the one request (ADR-1629): one client's requests share one pace, as one
command line's transfers do, so when an origin's `RateLimit` field says its quota is used up (`r=0`), every later
request with `ratelimit-pace` to that origin on the same `CurlClient` waits in `SendAsync` until the quota resets
(`t`, else the `RateLimit-Policy` window `w`). Another client keeps its own pace.

```csharp
foreach (string item in items)
{
    // Against "RateLimit-Policy: "default";q=2;w=3", the third request waits for the window instead of getting 429.
    CurlResponse paced = await client.SendAsync(
        new CurlRequest(HttpMethod.Get, "https://api.example.com/items/" + item) { ExtensionOptions = [new("ratelimit-pace", null)] },
        cancellationToken);
    await paced.Body.DisposeAsync();
}
```

An extension that reads typed input or writes a notice to the user gets the request's own streams (ADR-1636), not the
host process's. `CurlRequest.StandardInput` is what `ws-repl` reads, UTF-8 lines sent as messages, with its end sending
the WebSocket close; `CurlRequest.StandardError` is where `oauth2-device` writes its "To sign in, open ... and enter the
code ..." line and `graphql` its errors. `null` (the default) gives an empty input and discards the notices, so a
`ws-repl` request with no input sends its close and ends at once. Neither stream is closed by the client.

```csharp
StringWriter notices = new();
CurlRequest chat = new(HttpMethod.Get, "ws://127.0.0.1:8080/chat")
{
    ExtensionOptions = [new("ws-repl", null)],
    StandardInput = new MemoryStream("hello\n"u8.ToArray()),
    StandardError = notices,
};
CurlResponse reply = await client.SendAsync(chat, cancellationToken);
await reply.Body.CopyToAsync(Console.OpenStandardOutput(), cancellationToken);
```

`--openapi` and `--http-file` rewrite the command line, so a request cannot carry them (ADR-1625). Two factory
members run the console's own expanders and parser instead and return the requests the console would send
(ADR-1630): `CurlRequest.FromOpenApi(descriptionPath, operationId, server, parameters)` for one operation of an
OpenAPI description, and `CurlRequest.FromHttpFile(path, environment)` for every request in a `.http` file, in file
order. The console's refusals are `CurlException`s with its exit code and its text after `curl: `.

```csharp
CurlRequest pet = CurlRequest.FromOpenApi("petstore.json", "getPet", parameters: [new("petId", "7")]);
foreach (CurlRequest request in CurlRequest.FromHttpFile("api.http", environment: "dev"))
{
    CurlResponse response = await client.SendAsync(request, cancellationToken);
}
```

What an extension's hooks produce comes back two ways, the ways the `curl` tool shows it (ADR-1631). Their `-v` info lines reach
`CurlRequest.Debug` as `CurlInfoType.Text` pieces - the text without the `* ` the tool prefixes, as libcurl's debug
callback gives every info line - and the values they offer `-w` appear in `CurlResponse.ExtensionResults`, by variable
name, complete once the body has been read to its end. `--structured-fields` gives `structured_fields` and
`structured_field.<name>`; any other extension that offers write-out values appears the same way, and
`TransferInfo.ExtensionResults` holds the same map.

```csharp
CurlRequest request = new(HttpMethod.Get, "https://example.com/")
{
    ExtensionOptions = [new("structured-fields", null)],
    Debug = (type, data) =>
    {
        if (type == CurlInfoType.Text)
        {
            Console.Write(Encoding.UTF8.GetString(data)); // Structured field Priority: Dictionary of 2: u=Integer 1; i=Boolean true
        }

        return 0;
    },
};
CurlResponse response = await client.SendAsync(request, cancellationToken);
await response.Body.CopyToAsync(Stream.Null, cancellationToken);
string? priority = response.ExtensionResults.GetValueOrDefault("structured_field.priority");
```

Curl's own diagnostic log - `--log-level` and `--log-file`, not `-v` - is set on the client (ADR-1631):
`CurlClientOptions.LogLevel` (a `CurlLogLevel`) and `LogFile`. `CurlClient.Create` writes the lines the tool
writes, `[<UTC time>] [<level>] [<component>] <message>`, to the file (created or truncated, UTF-8 without a byte
order mark) or to standard error, `Info` when only a file is named, nothing at `None`, and closes the file with the
client. A file that cannot be opened is not an error, as on the command line: the client logs nothing and
`CurlClient.LogFileOpenFailed` is `true`.

```csharp
await using CurlClient client = CurlClient.Create(new CurlClientOptions { LogLevel = CurlLogLevel.Verbose, LogFile = "curl.log" });
```

<!-- sample: options -->
```csharp
CurlRequest request = new(HttpMethod.Get, "https://example.com/redirected")
{
    Headers = [new("Accept", "application/json"), new("X-Trace", "42")],
    Http = new CurlHttpOptions { FollowLocation = FollowLocation.All, MaxRedirects = 5 },
    Network = new CurlNetworkOptions { TcpKeepAlive = true },
};
CurlResponse response = await client.SendAsync(request, cancellationToken);
await response.Body.DisposeAsync();
```

## Trust a test server

Against a server with a self-signed certificate, `curl -k` is `Tls.Origin.VerifyPeer = false` and
`Tls.Origin.VerifyHost = false`: `CurlTlsOptions.Origin` holds the settings for the origin server, and
`CurlTlsOptions.Proxy` holds the same `CurlTlsPeerOptions` for an HTTPS proxy. `VerifyPeer` is the peer
check (the certificate chain leads to a trusted authority); `VerifyHost` is the host-name check (the
certificate names the host). Both default to `true`. Switching them off is for testing only: nothing then
proves who answers. The safer way is to trust the test server's own certificate authority with
`CertificateAuthorityBlob` (its PEM bytes; `CertificateAuthorityFile` takes a file), which keeps both checks on.

<!-- sample: trust -->
```csharp
CurlTlsPeerOptions skipChecks = new() { VerifyPeer = false, VerifyHost = false };
CurlRequest insecure = new(HttpMethod.Get, "https://localhost:8443/")
{
    Tls = new CurlTlsOptions { Origin = skipChecks },
};
CurlResponse first = await client.SendAsync(insecure, cancellationToken);
await first.Body.DisposeAsync();

CurlRequest trusted = new(HttpMethod.Get, "https://localhost:8443/")
{
    Tls = new CurlTlsOptions
    {
        Origin = new CurlTlsPeerOptions { CertificateAuthorityBlob = testCertificateAuthorityPem },
    },
};
CurlResponse second = await client.SendAsync(trusted, cancellationToken);
await second.Body.DisposeAsync();
```

## Upload a body

`CurlContent` is the type of `CurlRequest.Body`. A `byte[]` converts to it implicitly
(`CurlContent.FromBytes`; a `null` array is no body), `CurlContent.FromStream` uploads a stream (give its length when you
know it), and `CurlContent.Empty` is an empty body.

A `PUT` with a body that is not multipart is an upload, as `curl -T` sends it: to `syslog://`, one message for each
line, where a `POST` sends the body as one message, as `-d` does. An extension scheme that takes only `-d` (`mcp://`)
gets the body as `-d` data with `PUT` as the method.

<!-- sample: upload -->
```csharp
CurlRequest json = new(HttpMethod.Post, "https://example.com/items")
{
    Headers = [new("Content-Type", "application/json")],
    Body = "{\"name\":\"widget\"}"u8.ToArray(),
};
CurlRequest large = new(HttpMethod.Put, "https://example.com/upload")
{
    Body = CurlContent.FromStream(file, length: file.Length),
};
await (await client.SendAsync(json, cancellationToken)).Body.DisposeAsync();
await (await client.SendAsync(large, cancellationToken)).Body.DisposeAsync();
```

(This sample also assumes a `file` stream.)

A stream body is read through `CURLOPT_READFUNCTION` and moved through `CURLOPT_SEEKFUNCTION`, to any offset when
the stream can seek. So the `resumable-upload` extension resumes a broken upload from the server's offset (a `HEAD`,
then a `PATCH` from there) for a `byte[]`, a seekable stream and a file, as the `curl` tool does. A stream that cannot
seek is copied first, in memory up to a limit and in a temporary file past it, as the tool copies stdin (ADR-1632).

```csharp
CurlRequest resumable = new(HttpMethod.Put, "https://example.com/tus/report.txt")
{
    Body = File.ReadAllBytes("report.txt"),
    ExtensionOptions = [new("resumable-upload", null)],
};
await (await client.SendAsync(resumable, cancellationToken)).Body.DisposeAsync();
```

## Send a custom request

`CurlRequest.CustomRequest` is `CURLOPT_CUSTOMREQUEST` (`curl -X`): the text is sent unchanged, spaces and all, and wins over
the `HttpMethod`, which .NET restricts to a token. Use it for IMAP `STORE` and `MOVE`, and for FTP and POP3 commands.

```csharp
CurlRequest markSeen = new(HttpMethod.Get, "imap://example.com/INBOX")
{
    CustomRequest = @"STORE 1 +Flags \Seen",
};
CurlRequest move = new(HttpMethod.Get, "imap://example.com/INBOX") { CustomRequest = "MOVE 1 Archive" };
```

## Upload multipart

`CurlMultipartContent` is a `CurlContent` made of immutable `CurlMimePart`s: text, bytes, a file
path, a stream or a nested multipart, each with an optional name, file name, content type, encoder
and headers.

<!-- sample: multipart -->
```csharp
CurlMultipartContent form = new(
    CurlMimePart.Text("title", "Holiday"),
    CurlMimePart.Bytes("photo", new byte[] { 0xFF, 0xD8, 0xFF }) with
    {
        FileName = "photo.jpg",
        ContentType = "image/jpeg",
    });
CurlRequest request = new(HttpMethod.Post, "https://example.com/albums") { Body = form };
CurlResponse response = await client.SendAsync(request, cancellationToken);
await response.Body.DisposeAsync();
```

## Cancel and handle errors

Cancelling the token aborts the transfer (also while its body is being read) and throws
`OperationCanceledException`. Every other failure, a timeout included, is a `CurlException` with the
`CurlCode` in `Code` and curl's error text as the message; `CurlCodeText.Of` gives curl's
`curl_easy_strerror` text for a code. Disposing the client cancels every transfer still running.

<!-- sample: cancel -->
```csharp
using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
timeout.CancelAfter(TimeSpan.FromSeconds(10));
try
{
    CurlResponse response = await client.SendAsync(new CurlRequest(HttpMethod.Get, "https://example.com/slow"), timeout.Token);
    await using Stream body = response.Body;
    await body.CopyToAsync(Stream.Null, timeout.Token);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancelled: the transfer was aborted.");
}
catch (CurlException failure)
{
    CurlCode code = failure.Code;
    Console.WriteLine($"curl error {(int)code}: {failure.Message}");
}
```

## Report progress

Set `CurlRequest.Progress` to an `IProgress<CurlTransferProgress>`. Each report carries the
download and upload totals and counts so far, the speeds and a `CurlTransferPhase`
(`Connecting`, `Uploading` or `Downloading`), and arrives on one of the engine's threads, so `Progress<T>`
is the usual way to hop to your own context. A sink that throws aborts the transfer with a
`CurlException`.

<!-- sample: progress -->
```csharp
Progress<CurlTransferProgress> progress = new(report =>
    Console.WriteLine($"{report.Phase}: {report.DownloadNow} of {report.DownloadTotal} bytes"));
CurlRequest request = new(HttpMethod.Get, "https://example.com/big.iso") { Progress = progress };
CurlResponse response = await client.SendAsync(request, cancellationToken);
await response.Body.CopyToAsync(Stream.Null, cancellationToken);
```

## See what the server said

Set `CurlRequest.Debug` (`CURLOPT_DEBUGFUNCTION`) to take the trace `curl -v` writes: the callback gets each
piece with its `CurlInfoType` (`Text`, `HeaderIn`, `HeaderOut`, `DataIn`, `DataOut`), and setting it makes the
request verbose. With `MailRecipientAllowFails`, each server reply to a `RCPT TO` is a `HeaderIn` piece, `550 ...`
for a refused recipient and `250 ...` for an accepted one, which the response's 250 status does not show. The
pieces are exactly the bytes `curl -v` prints, so whatever `-v` hides never reaches the callback (ADR-1341).

## Use a WebSocket

`CurlClient.ConnectWebSocketAsync` connects (`CurlWebSocketOptions` turns off the automatic pong
or selects raw mode) and returns a `CurlWebSocket`. `ReceiveAsync` gives one whole
`CurlWebSocketMessage` (fragments joined; its `CurlWebSocketMessageType` is `Text`, `Binary`,
`Close`, `Ping` or `Pong`), `ReadMessagesAsync` yields messages through the peer's close, and
`SendTextAsync`, `SendAsync`, `PingAsync`, `PongAsync` and `CloseAsync` send. `ReceiveFrameAsync`
(giving a `CurlWebSocketFramePiece`), `SendFrameAsync`, `SendRawAsync` and `CurrentFrame` are the
frame-level API.

<!-- sample: websocket -->
```csharp
await using CurlWebSocket socket = await client.ConnectWebSocketAsync("wss://example.com/chat", cancellationToken);
await socket.SendTextAsync("hello", cancellationToken);
await foreach (CurlWebSocketMessage message in socket.ReadMessagesAsync(cancellationToken))
{
    if (message.Type == CurlWebSocketMessageType.Text)
    {
        Console.WriteLine(message.Text);
    }
}

await socket.CloseAsync(cancellationToken: cancellationToken);
```

## Run concurrent transfers

Every `SendAsync` of a client runs on one shared multi handle, so starting several and awaiting
them together overlaps them; `CurlClientOptions.MaxConnections` and `MaxConnectionsPerHost` limit
the connections.

<!-- sample: concurrent -->
```csharp
string[] urls = ["https://example.com/a", "https://example.com/b", "https://example.com/c"];
Task<CurlResponse>[] transfers = [.. urls.Select(url => client.SendAsync(new CurlRequest(HttpMethod.Get, url), cancellationToken))];
foreach (CurlResponse response in await Task.WhenAll(transfers))
{
    await using Stream body = response.Body;
    await body.CopyToAsync(Stream.Null, cancellationToken);
}
```

The multi handle runs each transfer on thread-pool threads, which wait on a task while the handle runs their
callbacks. The .NET thread pool adds a thread for such a wait at once only below the GC's high-memory load, so a
program running several transfers at once sets the switch that lifts that limit in its project file, as Curl's own
hosts do (BL-6299, ADR-1539):

```xml
<ItemGroup>
  <RuntimeHostConfigurationOption Include="System.Threading.ThreadPool.Blocking.IgnoreMemoryUsage" Value="true" />
</ItemGroup>
```

## Use it with HttpClient

`CurlHttpMessageHandler` is an `HttpMessageHandler` over a `CurlClient` that it does not own, so
existing `HttpClient` code runs on curl's engine. It has the `SocketsHttpHandler` properties
`AutomaticDecompression`, `AllowAutoRedirect` (default `true`), `MaxAutomaticRedirections`,
`Credentials`, `PreAuthenticate`, `UseCookies`, `CookieContainer`, `Proxy`, `UseProxy` and
`DefaultProxyCredentials`. HTTP versions 1.0 to 3.0 are accepted, and `VersionPolicy` is honoured.

<!-- sample: httpclient -->
```csharp
using CurlHttpMessageHandler handler = new(client)
{
    AutomaticDecompression = DecompressionMethods.All,
    MaxAutomaticRedirections = 10,
};
using HttpClient http = new(handler);
string text = await http.GetStringAsync("https://example.com/", cancellationToken);
```

## Cookies, HSTS and Alt-Svc

`CurlStores` holds a `CurlCookieStore` (Netscape cookie-file lines), a `CurlHstsStore` and a
`CurlAltSvcStore` (with `CurlAltSvcEntry` lines), each loadable from and savable to curl's file
format. Give clients one `CurlStores` through `CurlClientOptions.Stores` to share it; otherwise
`CurlClient.Stores`, `Cookies`, `Hsts` and `AltSvc` make the client's own on first use.

## What differs from HttpClient

- `SendAsync` does not follow redirects, decompress or keep cookies unless you set the options
  (`CurlHttpOptions`, the stores); `CurlHttpMessageHandler` gives `HttpClient`'s defaults instead.
- Failures are `CurlException` (with curl's code), not `HttpRequestException`; the handler
  converts them.
- A non-2xx status is a normal `CurlResponse`; nothing throws for it.
- `Headers` is an ordered list keeping the casing and duplicates received, not a header table.
- A request header with an empty value removes that header, as `curl -H "Name:"` does; to send a
  header with no value on purpose, name it in `CurlRequest.EmptyHeaders` (`curl -H "Name;"`), and
  `RemovedHeaders` removes a default header libcurl adds.
- The body stream is async-only: a synchronous `Read` throws `NotSupportedException`.
- There is no `HttpClient.Timeout`; use `CurlClientOptions.Timeout` and `ConnectTimeout`.

## Public types

| Type | What it does |
| --- | --- |
| `CurlClient` | Sends requests, opens WebSockets, owns the stores and the shared multi handle. |
| `CurlClientOptions` | The defaults for every transfer of a client, and its diagnostic log (`LogLevel`, `LogFile`). |
| `CurlLogLevel` | none, error, warning, info or verbose: the `--log-level` of the client's diagnostic log. |
| `CurlRequest` | One request: method, URL, headers, body, option groups and progress sink. |
| `CurlResponse` | Status, version, headers, trailers, transfer info and the streamed body. |
| `CurlContent` | A request body: bytes, a stream or multipart. |
| `CurlMultipartContent` | A multipart body. |
| `CurlMimePart` | One part of a multipart body. |
| `CurlTransferProgress` | One progress report. |
| `CurlTransferPhase` | Connecting, uploading or downloading. |
| `CurlException` | The one exception for a failed transfer, with its `CurlCode`. |
| `CurlCodeText` | curl's error text for a `CurlCode`. |
| `CurlWebSocket` | An open WebSocket connection. |
| `CurlWebSocketOptions` | Auto-pong and raw-mode switches for a WebSocket. |
| `CurlWebSocketMessage` | One whole WebSocket message. |
| `CurlWebSocketMessageType` | Text, binary, close, ping or pong. |
| `CurlWebSocketFramePiece` | A piece of a frame from `ReceiveFrameAsync`. |
| `CurlHttpMessageHandler` | An `HttpMessageHandler` over a `CurlClient`. |
| `CurlStores` | The cookie, HSTS and Alt-Svc stores of a client. |
| `CurlCookieStore` | Cookies as Netscape cookie-file lines. |
| `CurlHstsStore` | HSTS entries. |
| `CurlAltSvcStore` | The alt-svc cache. |
| `CurlAltSvcEntry` | One alt-svc cache line. |
| `CurlNetworkOptions`, `CurlTlsOptions`, `CurlTlsPeerOptions`, `CurlProxyOptions` | The transport option groups. |
| `CurlHttpOptions`, `CurlAuthenticationOptions`, `CurlFtpOptions`, `CurlSshOptions`, `CurlMailOptions`, `CurlTftpOptions`, `CurlTelnetOptions`, `CurlRtspOptions` | The protocol option groups. |
| `CurlDnsOptions` | The `dns://` extension's `--dns-json` and `--dns-transport`, set on `CurlRequest.Dns` (ADR-1319). |

## Folder map

Every folder of `Curl.Api` is one concern; the namespace is `Curl.Api` (`Curl.Api.Errors` for
`Errors/`).

| Folder | Holds |
| --- | --- |
| `Client/`, `Composition/` | `CurlClient` and `CurlClientOptions`; the half of `CurlClient` that builds its engine (`Create`). |
| `Messages/` | `CurlRequest`, `CurlResponse` and the `SendAsync` half of `CurlClient`. |
| `RequestBodies/`, `Mime/` | `CurlContent` and its bytes and stream bodies; `CurlMultipartContent` and `CurlMimePart`. |
| `ResponseBodies/` | The streamed, async-only `CurlResponse.Body`. |
| `Options/` | The transport and protocol option groups and their guards. |
| `Cancellation/`, `Progress/` | Cancelling a transfer by token; `CurlTransferProgress` reporting. |
| `Concurrency/` | The shared multi handle behind every `SendAsync`, and the connection limits. |
| `Stores/` | `CurlStores` and the cookie, HSTS and Alt-Svc stores. |
| `WebSockets/` | `CurlWebSocket` and its messages. |
| `HttpMessageHandler/` | `CurlHttpMessageHandler` (`Core/`, `Versions/`, `Proxy/`, `Behaviour/`). |
| `Errors/` | `CurlException` and `CurlCodeText`. |

## Quality gates and sibling projects

`Curl.Api` is held to the solution's gates: 100% line and branch coverage from the fast tests,
cyclomatic complexity at most 10 per method and a CRAP score at most 30. Its tests are
`Curl.Api.UnitTests`, which also test `Curl.Api.UnitLibrary`: run
`dotnet test Hosts/Api/Curl.Api.UnitTests --filter "TestCategory!=Integration"`. `Curl.Api` references [`Curl.Api.UnitLibrary`](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Api/Curl.Api.UnitLibrary/README.md) (the engine contracts, callbacks, codes, info and option records that carry
no I/O) and `Curl.Engine.UnitLibrary` (the engine it sends through); `Curl.Api` is not itself a
`Curl.<Area>.UnitLibrary`, but a naming exception like [`Curl.Console`](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Curl/Curl.Console/README.md) and [`Libcurl`](https://github.com/StewartScottRogers/Curl/blob/master/Hosts/Libcurl/Libcurl/README.md), the libcurl-faithful programming interface over the same engine. Terms are those of the [Glossary](https://github.com/StewartScottRogers/Curl/blob/master/Documentation/Wiki/Glossary.md).

## Get the package

Releases are on nuget.org: `dotnet add package Surly.Curl.Api` adds the latest from there. The `preview` pre-release on GitHub is a test build of `master` and never reaches nuget.org. To use it, download `Surly.Curl.Api.<version>.nupkg` (and check it against `SHA256SUMS`) from https://github.com/StewartScottRogers/Curl/releases/tag/preview into a folder, then add it from that folder with `dotnet add package Surly.Curl.Api --prerelease --source <folder>`. The package bundles the Curl libraries it needs, so it restores nothing else.
