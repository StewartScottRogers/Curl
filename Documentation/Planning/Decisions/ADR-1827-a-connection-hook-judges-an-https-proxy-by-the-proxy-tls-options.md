# ADR-1827: A connection hook judges an HTTPS proxy by the --proxy-* TLS options

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7239)
- Amends: [ADR-1055](ADR-1055-a-connection-hook-layers-curls-tls-over-its-own-stream.md) (which TLS provider a connection hook is handed)

## Context

A connection hook that supplies only the bytes (`--ssh-jump`, `--wireguard`, `--npipe`, `--vm-socket`) runs curl's TLS handshake
itself, with the one provider the host hands it: the origin's. For a plain `http://` URL through an `https://` proxy the target of
that handshake is the proxy. So `-k`, which names trust for the origin only, turned off the proxy's certificate check, and
`--proxy-cacert` and `--proxy-insecure` were passed over (measured under `--ssh-jump`: `-k` gave 200 where curl gives exit 60).

## Decision

- The hosts hand a hook a `ForwardProxyAwareTlsProvider`. Its `TrustedFor(target)` (ADR-1815) gives the provider built from the
  `--proxy-*` options when `ConnectTarget.IsForwardProxy` is set, and the origin's otherwise, as `TcpConnector` chooses on
  curl's own connections. The proxy's handshake is reported as a proxy's.
- Every connector that runs the handshake asks `TrustedFor` first. `--npipe` and `--vm-socket` did not, and do now.
- The hook's interface is unchanged. Handing it two providers was the alternative; each hook would then have to choose, and one that
  forgot would again judge the proxy by `-k`.

## Consequences

- A command line that relied on `-k` for an `https://` proxy under one of these options now fails with exit 60, as it does without
  the option. `--proxy-insecure` or `--proxy-cacert` is the answer.
- An extension's own request through such a proxy is judged the same way.
