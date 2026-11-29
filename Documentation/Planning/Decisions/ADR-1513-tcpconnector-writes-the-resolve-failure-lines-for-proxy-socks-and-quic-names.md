# ADR-1513: `TcpConnector` writes the resolve failure lines for proxy, SOCKS and QUIC names

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6161
- Decided by Claude under Stewart's delegation

## Context

Only a direct connect (and a forward proxy) wrote curl's `-v` lines for a name that did not
resolve. A tunnelling or SOCKS proxy, a SOCKS destination, a CONNECT-UDP proxy and a QUIC
destination failed with the right exit code and no resolve line.

Measured on 2026-11-29 on the reference build (Git for Windows ucrt64, curl 8.22.0, Schannel),
`-s -v` with three transfers to one `.invalid` name:

- Unresolved proxy (`-p -x http://`, `-x socks4://`, `socks4a://`, `socks5://`, `socks5h://`,
  `--preproxy socks5://`): `Could not resolve proxy: H` twice and `Could not resolve: H:P`; from
  the negative DNS cache entry `Negative DNS entry`, `Could not resolve proxy: H`,
  `Could not resolve: H:P`, `Could not resolve: H`. The entry usually answers the third transfer;
  some runs of the same command had it answer the second.
- Unresolved SOCKS4 or SOCKS5 destination (a loopback proxy): the same lines with
  `Could not resolve host:` and the destination's port, and no other failure line.

That build has no HTTP/3. curl.se's 8.18.0 build (ngtcp2) writes the same lines for `--http3`,
`--http3-only` and a plain `https://` transfer to an unresolved name, one set per transfer,
`--http3` included, and refuses `--http3-only` through an HTTP proxy before resolving.

## Decision

- Every one of these resolves writes the lines a direct connect writes (ADR-0366, ADR-1505),
  naming `proxy` for a proxy and `host` for a destination.
- A SOCKS destination that does not resolve writes no further `-v` line: the SOCKS handshakes no
  longer repeat the exit 6 message. An answer with no IPv4 address is unresolved to SOCKS4.
- A QUIC connect (direct or CONNECT-UDP) writes the lines only when no TCP attempt takes part in
  the same transfer, that is under `--http3-only`. Under `--http3`, and after a TCP attempt an
  `--alt-svc` entry put first, the TCP attempt's resolve writes them.

## Consequences

`--http3` shows one set of failure lines, as curl does. Each QUIC and TCP look-up still counts
towards the negative DNS entry, so `--http3` reaches it after one transfer, as curl.se's build
does.
