# Curl.Extended.Protocol.Memcached.UnitLibrary: how it works

- `Url/MemcachedUrlCommand` reads the URL's path and query into one command, or a refusal (exit 3) that names the bad key, number or query key;
  a path that names no command with its number of segments gives `No memcached command found in the URL`.
  `MemcachedCommandShape` is the table of commands: what each takes and how its reply is laid out.
- `Wire/MemcachedRequestEncoding` writes the request. `MemcachedReplyReader` reads lines and data blocks off a
  connection; `MemcachedReply` reads one command's reply and gives what is written, or throws
  `MemcachedReplyException` with the exit code.
- `Client/MemcachedProtocolHandler` refuses what it can before connecting, reads the data (`MemcachedRequestData`),
  and asks the connector for a connection keyed `memcached`. `MemcachedExchange` sends, receives and writes, and marks
  the connection reusable only when the reply was read to its end and the next command can follow it: success, a missing
  key, or an item not stored.
- `Login/MemcachedLogin` asks `version` on a new connection when there are credentials and logs in only if asked to.
  Connections are pooled per scheme and user name, so a reused one is not asked again.
