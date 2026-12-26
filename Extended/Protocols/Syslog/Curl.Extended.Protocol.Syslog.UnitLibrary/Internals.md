# Internals: Curl.Extended.Protocol.Syslog.UnitLibrary

So far the library turns a URL and the text to send into RFC 5424 messages. It opens no connection, is in no catalogue,
and `curl` does not serve its schemes yet.

## `Url/`

`SyslogUrl.Read` reads a `syslog:` or `syslogs:` URL into the collector's host and port (514, or 6514 for `syslogs`) and
a `SyslogMessageHeader`. The path must be `/`. `SyslogQuery` reads the keys `facility`, `severity`, `host`, `app`,
`procid`, `msgid`, `time` and `sd` and gives each its default; `SyslogSyntax` holds RFC 5424's header rules and the
priority names; `SyslogTimestamp` checks `time`
and `SyslogStructuredData` checks `sd`. Every refusal is a `SyslogException` with exit 3.

## `Message/`

`SyslogMessageBuilder.Build` gives one message: `<PRI>1`, the header fields, then a space and the text's bytes, or
nothing after STRUCTURED-DATA when the text is empty. It does not frame: TCP's and TLS's octet count is the transport's.
`SyslogUploadLineReader.ReadLineAsync` gives a `-T` upload's lines one at a time, without their endings, skipping empty
ones; a line over 1 MiB is exit 55.
