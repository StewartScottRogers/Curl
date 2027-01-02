# ADR-2058: An extended scheme declares whether it sends credentials and a bearer token, and refuses what it cannot send

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7722)

## Context

ADR-2056 made `coap` refuse `-u` and `--oauth2-bearer`. `dns` dropped both without a word, and so did ten other schemes, `syslog`
among them, with `--oauth2-bearer`. Nothing made the author of a scheme decide. `webtransport` was thought to drop them too, but
sends both as `authorization` on its CONNECT.

## Decision

`RequestOptions`, by which each extended scheme declares what it understands (ADR-2006), gains `Credentials` (`-u`, a netrc file
or the URL's user name) and `BearerToken`. Composition refuses one that is given and not declared with exit 4, before anything
is connected. The declaration test lists every scheme, so a new one has to decide.

- `dns` understands neither.
- `amqp`, `amqp1`, `grpc`, `memcached`, `nats`, `redis`, `smb`, `stomp`, `syslog` and `xmpp` refuse `--oauth2-bearer`, which they
  dropped. `syslog` keeps its own refusal of `-u`, and `coap` its own of both.
- `az`, `gs`, `kafka`, `mcp`, `mqtt5`, `oci`, `s3`, `signalr`, `socketio`, `webtransport` and the `curl-proto` helpers use both
  or refuse one with words of their own.

## Consequences

A netrc file whose `default` entry matches every host now stops `dns` too, as it stops `coap`. `mqtt5` declares one answer for its
three schemes: only `mqtt5+ws` has a field for a bearer token, a header or a cookie, so `mqtt5` and `mqtt5s` refuse `--oauth2-bearer` (BL-7725), `-H` and `-b` (BL-7735) with exit 4 themselves.
