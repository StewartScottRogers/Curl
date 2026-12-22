# ADR-1716: `--dns-over-tls` and `--dns-over-quic` reach their server through the selected proxy

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7094. Extends ADR-1070 and ADR-1701.

## Context

`--dns-over-tls` dialled its server with a connector that knew no proxy, and `--dns-over-quic` opened a UDP socket straight to
its server. So with `-x socks5://...` the transfer went through the proxy while each lookup showed the DNS server the client's
address, and neither the help nor an ADR said so. ADR-1701 fixed the same fault for Oblivious DoH and lends every resolver hook
the host's proxy selector. That selector takes an `http` or `https` URL, and these servers are given as `host:port`. UDP has a way
through a proxy too: ADR-1546 has CONNECT-UDP (RFC 9298) through an HTTP proxy and UDP ASSOCIATE (RFC 1928) through a SOCKS5 one.

## Decision

- **`https://<host>:<port>/` stands for the server** in both options, because the connection is TLS. So `-x`, the SOCKS options,
  `https_proxy`, `ALL_PROXY`, `--preproxy`, `--noproxy` and `NO_PROXY` choose as they do for an `https` URL on that host.
- **`--dns-over-tls` always asks for a tunnel**: CONNECT through an HTTP or HTTPS proxy, the SOCKS handshake through a SOCKS one.
  The TLS handshake with the DNS server runs inside it, so `--cacert`, `--capath`, `-k`, `--ssl-no-revoke` and the certificate
  checks of ADR-1703 judge the DNS server as before, a check still being given the server's own port.
- **`--dns-over-quic` sends its datagrams through the proxy** as ADR-1546 has it for the UDP-based protocols: CONNECT-UDP through an
  HTTP or HTTPS proxy, UDP ASSOCIATE through a SOCKS5 or SOCKS5h one.
- **Both fail closed.** Proxy text that cannot be used, a proxy that does not answer or refuses, and for `--dns-over-quic` a SOCKS4
  proxy, which has no UDP, leave the name unresolved (exit 6). No direct connection takes their place.
- **`--dns-over-quic` behind `--preproxy` and an HTTP proxy also fails.** `TcpConnector` dials the HTTP proxy of a CONNECT-UDP tunnel
  directly, without the pre-proxy (read from the code), which would show that proxy the address the pre-proxy hides. BL-7107 is to
  add the pre-proxy there and then lift this refusal.
- **An HTTPS proxy is verified with the `--proxy-*` trust options and `--proxy-cert`**, as in ADR-1701.
- The proxy's own name is resolved with curl's resolver, as the DNS server's own name is where the client resolves it (`socks5://`,
  `socks4://`); an HTTP, `socks5h://` or `socks4a://` proxy is sent the name.

## Consequences

- A user who gave `-x` for the transfer, or has `https_proxy` set, now sends the lookups there too. An HTTP proxy that allows CONNECT
  to port 443 only, or has no CONNECT-UDP, refuses them, and the transfer ends with exit 6; `--noproxy <dns server>` connects directly.
- As in ADR-1701 a proxy credential is sent as `Basic` only: `--proxy-digest`, `--proxy-ntlm`, `--proxy-anyauth`, `--proxy-header` and
  the `--socks5-gssapi` settings do not reach these connections.
- Without a proxy nothing changes.
