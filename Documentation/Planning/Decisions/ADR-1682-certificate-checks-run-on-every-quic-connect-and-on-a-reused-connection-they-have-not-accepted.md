# ADR-1682: Certificate checks run on every QUIC connect, and on a reused or resumed connection they have not accepted

- **Status:** Accepted; extended by ADR-1695 to the handshakes extensions run themselves and by ADR-1715 to kept connections secured in place
- **Date:** 2026-12-21

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6982 (EXT-229). It replaces what
ADR-1016 said of QUIC connects and of reused connections, and ADR-1126's "Left out" entry on QUIC.

## Context

`--mldsa-verify`, `--require-sct` and `--dane` are certificate check hooks (ADR-1016). A QUIC connect reported no
certificates, and a connect that reported none was taken to have had no TLS, so `--http3`, `--http3-only` and a move to
HTTP/3 through `--alt-svc` skipped every check with exit 0. The server being checked could cause that itself by sending
an `Alt-Svc` header. Measured against Caddy 2.11.9 on 2026-12-21, three more ways skipped a check: a later `--next` group with
the option reused a connection an earlier group had opened without it, over HTTP/2 and HTTP/3 alike;
`--ws-extended-connect` connects through the connector lent to transfer hooks, which was not a checking one; and on
Linux a TLS session resumed from `--ssl-sessions` over TCP carries no certificate, so it counted as having had no TLS.

## Decision

- **The QUIC chain is checked, not avoided.** `MultiplexedConnectResult.PeerCertificates` carries the DER of what the
  server sent, filled by `QuicDialer`, kept by `SocketCallbackConnector` and passed on by `ToConnectResult`. Falling
  back to TCP was the alternative; it would leave `--http3-only` unusable with a check.
- **A connect with TLS is checked even when it reported no certificate**: every QUIC connect, and a TCP one to a TLS target.
  The hook is given an empty chain, which `--mldsa-verify` and `--require-sct` refuse and `--dane` refuses when it finds usable
  TLSA records. A connector that forgets to report its chain cannot let it through.
- **No session is resumed while a check is active**, except an FTPS control connection's by its own data connections
  (ADR-1690, which replaced turning resumption off as `--no-sessionid` does). Every other new connection sends a certificate to
  check. `Curl.Api` does not limit resumption, so there a session its hand-built TLS client took from its cache is judged on
  the empty chain.
- **A reused connection is checked unless these checks already accepted it.** `CertificateCheckHooks` remembers each
  chain it let stand by the list the connect reported, which the pool hands back on each reuse. A connection opened by
  a group without the option, or still being checked for a parallel transfer, is therefore checked for itself, and a
  second URL on an accepted connection costs no second DANE lookup.
- **The connector lent to transfer and scheme hooks checks too** (`TransferHookServices.Connector`), in `Curl.Console` and in the
  engine `Curl.Api` uses, so every TLS connection such a hook opens, an OAuth 2.0 token request included, is held to the
  group's checks.
- **DANE asks for the same name over HTTP/3 as over TCP**, `_<port>._tcp.<host>`, with the origin's host and port even when an
  Alt-Svc entry names another: the records that name the `https` service bind it whichever transport carries it, and an
  alternative service cannot choose its own TLSA name.

A refusal keeps ADR-1016's shape: the connection is closed with nothing sent and the transfer ends with exit 60. With
`--http3` the TCP attempt that follows is checked as well.

## Consequences

- `%{num_certs}`, `%{certs}` and `CURLINFO_CERTINFO` now describe the server's chain over HTTP/3, as curl 8.24.0's do (measured:
  `--http3-only -w '%{num_certs}'` prints 1 for a one-certificate chain); the QUIC connect result had no certificates to report before.
- A group with a check neither reads nor adds sessions of its connections to the `--ssl-sessions` file.
- The routes the checks cover, after BL-7068 (ADR-1695):

  | Connection | Checked | DANE name |
  | --- | --- | --- |
  | TLS over TCP through the connector, the origin behind a proxy included | when connected, and when reused unless accepted before | `_tcp` |
  | In-place upgrade (STARTTLS, `AUTH TLS`) | after the handshake, and when reused unless accepted before (ADR-1715) | `_tcp` |
  | FTPS data connections | after the handshake, resumed or not, on the control connection's port (ADR-1690) | `_tcp` |
  | HTTP/3: `--http3`, `--http3-only`, Alt-Svc | when connected, and when reused unless accepted before | `_tcp` |
  | Connections transfer and scheme hooks open through the lent connector | as the connector's | `_tcp` |
  | `webtransport://` | after the QUIC handshake, before the first stream | `_tcp` |
  | `dns://` with `--dns-transport quic` | after the QUIC handshake, before the query | `_udp` |
  | `coaps://` | after the server's flight, before the key exchange | `_udp` |
  | The `--dns-over-quic` resolver | after the QUIC handshake, before the first query; a refusal ends as exit 6 | `_udp` |

- Not covered: the TLS connections over TCP to a
  `--dns-over-tls`, Oblivious DoH or `--doh-url` resolver (ADR-1695).
