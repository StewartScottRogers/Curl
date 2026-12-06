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

## Amendment, 2026-12-05: an HTTP or HTTPS proxy carries the datagrams in a CONNECT-UDP tunnel (BL-6468)

Decided by Claude under Stewart's delegation. The exit 97 refusal above now holds only for a SOCKS proxy (until BL-6469
adds UDP ASSOCIATE). Through an HTTP or HTTPS proxy (`-x http://...`, `--proxy1.0`, `-x https://...`, `ALL_PROXY`),
`coap://`, `coaps://`, `webtransport://`, `dns://` over UDP (the default) and `--dns-transport quic` send their
datagrams in a CONNECT-UDP tunnel (RFC 9298): `GET http://proxy:port/.well-known/masque/udp/<host>/<port>/` with
`Upgrade: connect-udp` and `Capsule-Protocol: ?1`, each datagram a `DATAGRAM` capsule with context ID 0 (RFC 9297).
A UDP `dns://` query through an HTTP proxy no longer falls back to TCP; through a SOCKS proxy it still does.

- The tunnel is curl's own: `IConnector.OpenUdpTunnelAsync` (default exit 7, `CONNECT-UDP is not available on this
  connector`) is implemented by `Curl.Networking`'s `TcpConnector` with the code that already carries `--http3` through
  an HTTP proxy (BL-942): the `--connect-to` mapping, the proxy's resolve, dial and TLS handshake under the proxy's TLS
  options, the request with pre-emptive `Proxy-Authorization`, curl's `-v` lines, `--connect-timeout`, and exit 7
  `CONNECT-UDP tunnel failed, response <n>` for a refusal. The engine's connector wrappers and the extension
  certificate-check connector forward it. The `--masque` extension's own CONNECT-UDP client is not reused: an extended
  protocol may not reference another extension, and `--masque` takes a URI template rather than `-x`.
- `ProxyDatagramRoute.ConnectorFor` in `Curl.Protocol.Abstractions` picks the connector for a transfer: the
  `--masque` connector when it is in place, else `HttpProxyUdpTunnelConnector` (an `IProxyDatagramConnector` whose proxy
  resolves the target's host name) for an HTTP or HTTPS proxy, else curl's datagram connector, which the handlers still
  refuse to use through a proxy. The three handlers take curl's connector (`ProtocolHandlerServices.Connector`) for it.
- Refusal messages now name both routes: `... which reaches a proxy only through an HTTP proxy's CONNECT-UDP or
  --masque; give an HTTP proxy, --masque, or --noproxy to connect directly`.

Measured with the built `curl.exe` and `ALL_PROXY` naming a loopback listener that answers `403`: coap, coaps, dns over
UDP and over QUIC, and webtransport each sent `GET http://127.0.0.1:<proxy>/.well-known/masque/udp/127.0.0.1/<port>/
HTTP/1.1`, exited 7 with `CONNECT-UDP tunnel failed, response 403`, and no datagram reached the UDP socket on the target
port; with `-x socks5://` each still exits 97. `CurlUdpProxyTunnelIntegrationTests` pins the same through `-x`, and a
`coap://` GET and a UDP `dns://` query through a stand-in proxy that grants the tunnel complete with exit 0.

## Amendment, 2026-12-05: a SOCKS5 proxy carries the datagrams through its UDP relay (BL-6469)

Decided by Claude under Stewart's delegation. The exit 97 refusal above now holds only for a SOCKS4 or SOCKS4a proxy, which has
no UDP (RFC 1928 is SOCKS5's). Through a SOCKS5 or SOCKS5h proxy (`-x socks5://...`, `-x socks5h://...`, `ALL_PROXY`),
`coap://`, `coaps://`, `webtransport://`, `dns://` over UDP (the default) and `--dns-transport quic` send their datagrams through
the proxy's UDP relay (RFC 1928 section 7). A UDP `dns://` query through a SOCKS5 proxy no longer falls back to TCP; through a
SOCKS4 proxy it still does.

- The association is curl's own connector's: `TcpConnector.OpenUdpTunnelAsync`, which BL-6468 gave `IConnector` for CONNECT-UDP,
  opens a UDP ASSOCIATE association when the target's proxy is SOCKS5 or SOCKS5h, so the engine, pooling and certificate-check
  connectors that already forward it need no change. It resolves the proxy, dials it with `--connect-timeout`, runs the same
  greeting and authentication as a SOCKS5 TCP tunnel (`--socks5-basic`, `--socks5-gssapi`, a proxy credential), sends
  `UDP ASSOCIATE` from address and port all zeros (section 6: the client does not know them yet), and opens a UDP socket to the
  relay the reply binds. A relay bound to `0.0.0.0` or `::` is reached at the proxy's own address, as SOCKS5 servers commonly
  answer; one named by host name is resolved. The TCP control connection stays open for the association's life and closes with
  the channel. `-v` shows `Opened SOCKS5 UDP association to <host> port <port> (via relay <address> port <port>)`.
- Each datagram goes to the relay behind section 7's header: `RSV` (0, 0), `FRAG` 0, then the destination's `ATYP`, `DST.ADDR`
  and `DST.PORT`. As for a SOCKS TCP tunnel, `socks5://` resolves the target locally and sends its first address (type 1 or 4),
  and `socks5h://` sends the host name (type 3) and resolves nothing locally; an address literal goes as an address for both.
  A datagram from the relay loses its header; one not from the relay, too short, with a reserved byte or `FRAG` other than 0, or
  an unknown address type is dropped (section 7: a client that does not reassemble fragments drops them).
- `ProxyDatagramRoute.ConnectorFor` gives `Socks5ProxyUdpAssociateConnector` (an `IProxyDatagramConnector`, whose
  `ProxyResolvesHostNames` is true for SOCKS5h only) for a SOCKS5 or SOCKS5h proxy, beside `HttpProxyUdpTunnelConnector` for an
  HTTP or HTTPS one. Refusal messages now name every route: `... which reaches a proxy only through an HTTP proxy's CONNECT-UDP,
  a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, or --noproxy to connect directly`.

These are extensions, tested against RFC 1928 rather than curl (ADR-0999). `CurlSocks5UdpAssociateIntegrationTests` runs the
composed `curl` against a loopback SOCKS5 stand-in: a `coap://` GET and a UDP `dns://` query through `-x socks5://` complete with
exit 0 and no datagram reaches the target's UDP socket, `-x socks5h://` with `coap://coap-target.invalid/` sends the name as
address type 3 and exits 0, and `-x socks4://` still exits 97 for coap, coaps, dns over QUIC and webtransport without a request
reaching the proxy.
