# Curl.Original.Protocol.Telnet.UnitLibrary

Phase 4.

Telnet, including option negotiation.

**URL schemes:** `telnet`

This library may reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing
else horizontal. Referencing another protocol library is a build break, and
`Curl.Protocol.Abstractions.UnitTests` fails if one appears.

Never construct a `Socket`, `SslStream` or `HttpClient` here. The seam is
`IConnector` (ADR-0005): `TelnetProtocolHandler` takes one in its constructor and
asks it for the `IConnection` to each URL's host and port (23 by default), so the
tests in the matching `.UnitTests` project drive this code from a scripted byte
stream with no network. A transfer proxy (`ITransferContext.Proxy`) goes into that
`ConnectTarget`, and the connector tunnels through it (ADR-0056); the handler holds no
proxy code.

A failed connect reports `closing connection #N`. Under `-f` (not `--fail-with-body`)
the connect target sets `ConnectTarget.FailsOnHttpErrorStatus`, and a proxy that refuses
the CONNECT with 400 or above makes it exit 22 (`The requested URL returned error: N`, or
`HTTP response code said error` after a `407` authentication problem), as curl 8.22.0
does (BL-6089).

## Layout

- `TelnetProtocolHandler` runs the session: sends `ITransferContext.Upload` (each
  `0xFF` doubled) while writing received data to `Output`, until the server closes.
- `TelnetReceiver` turns received bytes into output data and replies, byte for byte
  as curl 8.21.0 does; it is pure, with no I/O.
- `TelnetOptionSide` is RFC 1143 option state for one side of the connection.
- `TelnetOutbox` queues, in order, the reply writes a read calls for and the `-v` reports around them.
- `TelnetOptionParser` reads `ITransferContext.TelnetOptions` (`-t`) into
  `TelnetOptionValues` once connected, refusing a bad option with exit 48 or 49
  before a byte is sent. It first adds the `-u` user name as the NEW-ENVIRON variable
  `USER`, refusing a non-ASCII one with exit 43. `TTYPE`, `XDISPLOC` and `NEW_ENV` are negotiated; `BINARY=0`
  refuses BINARY both ways; `WS` makes this side offer NAWS and is the size sent once
  NAWS is agreed (0x0 without it, since curl agrees to NAWS regardless).

An upload send that fails ends the session with exit 55 and an output write that fails
with exit 23, as curl 8.21.0 on Windows does (measured in BL-077's Notes). A connection
read that fails depends on the platform. On Linux and macOS it ends the session with exit
56 `Recv failure: <text>`, as curl 8.18.0 on Linux does (ADR-1382, BL-5918). On Windows
it ends it with exit 0 (BL-077), except during the option negotiation (a reply the
connection did not take, or replies sent and no data written yet), where it is that exit
56 (ADR-1352, BL-5882), and except when it strikes an unanswered upload (upload bytes sent
in the session, and either a reply or upload bytes sent since data was last written, or
fewer than two reads' data written so far), where it is
exit 56 too (ADR-1418, BL-6012; ADR-1486, BL-6108). The handler's internal `RunsOnWindows` lets a test pick either
rule. Each negotiation reply goes out as its own write
through `TelnetOutbox`, which also queues the `-v` lines around it so they keep curl's
order; a reply write failing with a `SocketException` inside its `IOException` is
reported as `Sending data failed (N)` (its `NativeErrorCode`) and the session goes on,
as curl's `send_negotiation` and `sendsuboption` do (BL-1307); any other reply write
failure still ends it with exit 55.

Curl's own diagnostic log (`--log-level`, ADR-0222, BL-928): `TelnetDiagnosticLog`
writes component `telnet` from `ITransferContext.DiagnosticLog` - the failure that ends
a session (a failed connect included) as `error` with its `CurlExitCode`, an option
request or offer refused as `warning`, the session's start (host:port) and end (bytes
and ms) as `info`, and each `WILL`/`WONT`/`DO`/`DONT` received and sent as `verbose`,
logged by `TelnetReceiver` and `TelnetOptionSide`. The `ConnectTarget` carries the log
on. None of it changes a byte sent, written or reported.

`-v` and `--trace` (BL-935): after connecting, `TelnetTraceReporter` reports to
`ITransferContext.Events` each negotiation received and sent (`RCVD DO TERM TYPE`),
any other command received (`RCVD IAC NOP`), each subnegotiation received and sent in
`printsub`'s one-line pieces, each run of output data between commands as data
received (never anything sent, and no zero-byte block at the close), then the failure's
message unless curl prints it without `failf`, and `closing connection #N` after exit 23
or `shutting down connection #N` after anything else.

Every byte these classes send or write was measured against curl 8.21.0; the
captures are in BL-043's, BL-044's, BL-077's, BL-083's, BL-084's and BL-085's Notes and pinned by `TelnetProtocolHandlerTests`,
`TelnetProtocolHandlerTelnetOptionTests`, `TelnetProtocolHandlerUserNameTests` and
`TelnetProtocolHandlerWindowSizeTests`. Change behaviour only against a new
measurement.
