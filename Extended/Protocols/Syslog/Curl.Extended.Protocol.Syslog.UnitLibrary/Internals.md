# Internals: Curl.Extended.Protocol.Syslog.UnitLibrary

`curl` serves `syslog://` and `syslogs://` (TLS).

## `Url/`

`SyslogUrl.Read` reads a `syslog:` or `syslogs:` URL into the collector's host and port (514, or 6514 for `syslogs`) and
a `SyslogMessageHeader`. The path must be `/`. `SyslogQuery` reads the keys `facility`, `severity`, `host`, `app`,
`procid`, `msgid`, `time` and `sd` and gives each its default; `SyslogSyntax` holds RFC 5424's header rules and the
priority names; `SyslogTimestamp` checks `time` and `SyslogStructuredData` checks `sd`. Every refusal is a
`SyslogException` with exit 3.

## `Message/`

`SyslogMessageBuilder.Build` gives one message: `<PRI>1`, the header fields, then a space and the text's bytes, or
nothing after STRUCTURED-DATA when the text is empty. It does not frame: TCP's and TLS's octet count is the transport's.
`SyslogUploadLineReader.ReadLineAsync` gives a `-T` upload's lines one at a time, without their endings, skipping empty
ones; a line over 1 MiB is exit 55.

## `Client/`

`SyslogExtension` holds the description, `--syslog-transport`, the handler factory and the hook activator;
`SyslogTransferHook` hands the option to the handler as a `SyslogContext`. `SyslogProtocolHandler` refuses, before any
connection: an unknown transport (exit 2), a user name or password from `-u`, netrc or the URL (4; `--oauth2-bearer` is refused by composition, ADR-2058), a bad URL (3),
`--ssl-reqd` (64), and neither `-d` nor `-T` (2). `SyslogTexts` gives `-T`'s lines, or `-d`'s data; with `-T` it opens
no connection until a line with text is read, and with none sends nothing and succeeds. Nothing is written to the output.
`-T` adds no file name to a `syslog:` URL: `Curl.Cli`'s `UploadUrl` leaves it as typed (ADR-1972).

## `Transport/`

`SyslogTransportSelection` gives TLS for `syslogs:`, else the transport `--syslog-transport` names.
`Udp/SyslogUdpTransport` sends one datagram a message to the host's first address on an unconnected socket, so a closed port is never reported; through an HTTP or SOCKS5 proxy it
goes in the proxy's datagram tunnel, and through a SOCKS4 proxy it is exit 97. `Tcp/SyslogTcpTransport` connects
through `IConnector` (and the transfer's proxy); `Tcp/SyslogOctetCountingChannel` writes each message as its length, a
space and its bytes, and shuts down sending after the last. `Tls/SyslogTlsTransport` has the connector run the TLS
handshake (inside `--connect-timeout`, offering no application protocol), and `Tls/SyslogTlsChannel` frames as over TCP;
on TLS, shutting down sending sends `close_notify` first. It then reads until the collector closes or 1 second (half of
`-m` when smaller) passes, so a TLS 1.3 alert for a refused client certificate is exit 56 (ADR-2006). A failed send or
close is exit 55 (`SyslogSendFailure`), unless an alert is waiting.
