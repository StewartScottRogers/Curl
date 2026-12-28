# ADR-2006: what exit 0 promises for syslogs://, and how long curl waits for a refusal

- **Status:** Accepted
- **Date:** 2026-12-27

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7466 (fitness findings EXT-302
and EXT-308).

## Context

Under TLS 1.3 the client's handshake ends before the server has judged the client's certificate, so a collector's
refusal reaches curl after it has written its messages. curl sent `close_notify`, closed without reading and exited 0.
Syslog has no reply (RFC 5425), so the only answers there can be are an alert, a close, or silence. Separately, the
handshake ran outside `--connect-timeout`.

## Decision

- After the last message curl sends `close_notify`, ends the sending side and **reads until the collector closes**, for
  at most **1 second**, or half of `-m` when that is smaller, so that the wait alone cannot spend `-m`.
- An alert, a reset or any other failed read is **exit 56** with the same text curl gives that read on `https:`. A
  failed send or shutdown gives a waiting alert in place of exit 55.
- A close, with `close_notify` or without it, is success.
- **Silence is success.** Real collectors may keep the connection open, and a message that arrived must not become a
  failure. A collector that only closes on its client's `close_notify` costs one round trip; one that keeps the
  connection costs the second.
- The connector runs the handshake, so `--connect-timeout` covers it, with curl's text and exit 28.
- `syslog://` over TCP and UDP is unchanged: clear text carries no refusal.

## What exit 0 promises

For `syslogs://`: the messages were written to a connection whose handshake succeeded, and no alert or reset came back
before the collector closed or the wait ended. It does **not** promise that the collector received, accepted or stored
them: a refusal slower than the wait, or a collector that drops messages silently, still gives exit 0. The help texts and
`--ai-help extensions` say so.

## The socket keeps what it received

Shutting the send side down used to discard the bytes already received but unread (ADR-0770). Under a TLS connection
that reads afterwards, that drops whole records: on Linux, with 50 ms of delay, the collector's session tickets were lost
and the next record failed with `bad record mac`, or the alert itself was lost and the transfer exited 0.
`StreamConnection` now only shuts the send side down, and discards what is still unread when it is disposed, which keeps
ADR-0770's purpose (no reset over unread bytes) with the same effect for FTP, which disposes at once.
The discard at dispose takes at most 64 KiB, so a peer that keeps sending cannot hold the close (it gets a reset, as
curl's own close over unread bytes does), and the wait above ends at its limit however much a collector keeps sending.

FTPS uploads, which share the shutdown, were compared with curl 8.24.0 against a loopback server that closes the data
connection 3 seconds after the upload, never closes it, or keeps sending on it: both exit 0 in all three.

## The local end of a datagram (EXT-309, EXT-323)

`UdpDatagramConnector` takes `--interface`, `--local-port` and `--unix-socket`, so every protocol that opens its channel
through it gets them (syslog, the other datagram extensions, TFTP), bound as `QuicDialer` binds
(`LocallyBoundUdpChannel`). Measured on curl 8.24.0 with `tftp://`: `--local-port 25911` sends from port 25911;
`--unix-socket` fails with exit 7 `Failed to connect to <host>:<port> over unix://<path> ...`. For an unknown
`--interface` curl's `tftp://` ends with exit 28 and the bind text; Curl ends with exit 45, as both do for TCP.
The `-v` bind lines are not written for a datagram channel. With an interface or host to bind, a refused first datagram
does not move to the next address. `syslog://` to port 0 is exit 7, as over TCP.

## Query values, progress and retries (EXT-321, EXT-322, EXT-325, EXT-326)

In a `syslog://` query value `+` is a space, because that is what `--url-query` writes (a plus there is `%2B`); `time`
keeps `+`, its zone's sign. This changes ADR-1971's percent-decoding alone. Each message sent is reported to `--trace`
as sent data, in its transport's framing, and the upload's bytes to the progress meter. Standard input that was already
read and cannot rewind, as a `--retry` finds it, ends with exit 65 rather than sending what is left. `%{time_appconnect}`
needed no change of its own: the handshake now runs inside the connector (above), which times it.

## `tftp://` is curl's own, so it does what curl 8.24.0 does

Measured on Windows and Linux, downloads and uploads: `--interface`, `--local-port` (one port, a range, a port in use)
behave as TCP's do. With `--unix-socket` curl connects the stream socket and then cannot send datagrams: exit 7
`bind() failed; Invalid arguments` on Windows, exit 55 `Socket is connected` on Linux; a socket nothing listens on is
exit 7 `Failed to connect to ...`. `UdpDatagramConnector` does the same. An unknown interface name under a short `-m`
ends 28 in curl because resolving it as a host name outlasts `-m`, the same path TCP takes. The Kerberos and DNS
queries made on the side take no local end (`WithoutLocalEnd`), as before. HTTP/3, CONNECT-UDP and DoH are unchanged.

## Request options an extended scheme does not understand (EXT-312, EXT-324)

This extends ADR-1557 and ADR-1765 to every extended scheme. Each extension handler names the request options it
understands (`IDeclaresRequestOptions`); composition refuses any other with exit 4,
`<scheme>:// does not support <option>`, before the handler runs, so nothing is connected
(`UnderstoodRequestOptionRefusal`). The options are `-d`/`--json`, `-F`, `-T`, `-I`, `-X`, `-H`, `-z`, `-a` with `-T`,
`-Q` and `-b` with a cookie string; a handler that has its own refusal text for one declares it understood. `-A`, `-e` and a cookie file or jar are
left as they were: they change neither the data nor the operation, `Curl.Api` sets them for every URL, and the storage
schemes refuse them themselves (ADR-1557). Headers an extension hook added and the two lines `--json` adds do not count
as `-H`. A queue's `-I` is refused: none of AMQP or STOMP is asked to look without taking. `memcached`'s own data
rules keep exit 2, as its specification's cases say.
