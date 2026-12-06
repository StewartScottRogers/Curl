# ADR-1546: UDP-based extended protocols never bypass the selected proxy: dns:// tunnels or falls back to TCP, the rest refuse with exit 97

- Status: Accepted
- Date: 2026-12-05
- Decided by Claude under Stewart's delegation (EXT-153, BL-6460).

## Context

An outside fitness review (EXT-153) found that `-x` and `ALL_PROXY` were silently ignored for `coap://`, `coaps://`, `dns://`
(UDP and `--dns-transport tcp`) and `webtransport://`: each went straight to the target with exit 0 and no warning, while every
TCP extended protocol (redis, nats, amqp, mqtt5, grpc and the rest) tunnels through the proxy with CONNECT (ADR-0056). A user who
asks for a proxy and gets a direct connection has lost what the proxy was for, so this is a security defect.

The cause was the same in each library: the handler never looked at `ITransferContext.Proxy`. The DNS TCP, TLS and HTTPS
transports built their `ConnectTarget` without `Proxy`, and CoAP, DNS over UDP and QUIC, and WebTransport dial through the datagram
connector, which knows nothing of `-x`. The only way UDP reaches a proxy today is `--masque` (ADR-1153), whose datagram connector is
an `IProxyDatagramConnector`.

## Decision

- The DNS TCP, TLS and HTTPS transports set `ConnectTarget.Proxy` from the transfer, so the connector opens the tunnel (CONNECT for
  an HTTP proxy, the SOCKS handshake for a SOCKS one), as every other TCP handler does.
- A `dns://` query over UDP (the default) through a proxy goes over TCP through the proxy's tunnel instead (RFC 7766 section 5:
  every DNS server answers over TCP too), and `-v` says so: `dns:// over UDP cannot go through the proxy <host>:<port>; querying
  over TCP through it`.
- `coap://`, `coaps://`, `webtransport://` and `--dns-transport quic` have no TCP form, so through a proxy they fail with exit 97
  (`CURLE_PROXY`, the code curl gives `tftp://` through a SOCKS proxy) before anything is sent, with a message naming the scheme and
  the proxy and pointing at `--masque` and `--noproxy`.
- When the datagram connector is an `IProxyDatagramConnector` (`--masque`), the datagrams already go through a proxy, so every
  transport above keeps its own form.
- `--noproxy` and `NO_PROXY` work as for any scheme: they leave `ITransferContext.Proxy` unset, and the transfer connects directly.

## Consequences

- No extended protocol connects directly when a proxy is selected. Measured with the built `curl.exe` against a TCP capture
  listener on the proxy port and UDP sockets on the target ports: coap, coaps, webtransport and dns over QUIC exit 97 and send
  nothing; dns over UDP (through `ALL_PROXY`) and over TCP each send `CONNECT 127.0.0.1:27553 HTTP/1.1` to the listener.
- The refusals are an interim answer, not a decision to leave the feature out: BL-6468 routes these schemes through an HTTP proxy
  with CONNECT-UDP (RFC 9298), and BL-6469 through a SOCKS5 proxy with UDP ASSOCIATE (RFC 1928 section 7).
