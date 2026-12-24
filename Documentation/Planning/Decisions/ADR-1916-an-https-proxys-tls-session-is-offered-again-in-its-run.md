# ADR-1916: An HTTPS proxy's TLS session is offered again in its run

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7289)
- Amends: [ADR-1877](ADR-1877-a-tls-session-is-offered-again-in-its-run-only-to-the-same-server-by-the-same-route.md) (its consequence that a
  handshake with an HTTPS proxy keeps and offers no session)

## Context

`EngineComposition.CreateTransports` gave the HTTPS proxy's TLS provider no session cache, so every handshake with the proxy was a full one.

Measured with curl 8.24.0 (OpenSSL) on Linux: two `http://` URLs or `--next` groups through one HTTPS proxy, played by `openssl s_server -www`,
which closes each connection and says whether its handshake was `New` or `Reused`. TLS 1.2 and TLS 1.3 gave the same answers.

| Second transfer | curl 8.24.0 |
| --- | --- |
| the same settings, the same or another origin; the same `--proxy-cert` or `--proxy-pinnedpubkey` both times | resumes |
| `--proxy-insecure`, `--proxy-cert` or `--proxy-pinnedpubkey` added; the first or last removed | full handshake |
| another `--proxy-cacert`; `--proxy-ciphers` added; another proxy port; `--no-sessionid` | full handshake |
| the proxy's address as an origin first, or as an origin after | full handshake |
| the origin's `--ciphers`, `--tls-max` or `--pinnedpubkey` added | resumes |
| the origin's `-k` added or removed, or its `--cacert` added | full handshake |

## Decision

- The HTTPS proxy's provider shares the run's `TlsSessionCache` with the origin's. ADR-1877's key keeps the two apart: the peer's scheme is
  `https-proxy`, and the settings in the key are the `--proxy-*` ones.
- **The origin's `-k` and `--cacert` do not count for the proxy's session, though they do in curl.** They decide nothing about the proxy, whose own
  settings are all in the key, so no check is skipped. Only `-v` shows the difference.

## Consequences

- On Windows a proxy handshake that `SslStream` runs uses the system's cache, as before; this applies where the hand-built client runs it.
- No early data goes to a proxy: `--tls-earlydata` is not mapped to its options.
- A `--ssl-sessions` file now holds the proxy's TLS 1.3 sessions too. The curl measured is built without that option, so what curl writes for a
  proxy is not known.

## Alternatives considered

- **A cache of its own for the proxy.** The key already tells the two apart, and curl has one cache. Rejected.
