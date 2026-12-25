# ADR-1813: --masque opens no TCP connection past its proxy, and a pooled connection never crosses a tunnel's edge

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7161, EXT-269)
- Amends: [ADR-1153](ADR-1153-masque-runs-quic-and-http3-through-a-connect-udp-or-connect-ip-proxy.md) (curl's stream connector no longer serves TCP transfers) and [ADR-0285](ADR-0285-next-option-groups-share-one-connection-cache-and-reuse-on-matching-settings.md) (what two option groups compare)

## Context

ADR-1153 left curl's stream connector in place under `--masque`, so TCP stayed direct. `--http3` races QUIC against TCP, so when
the MASQUE proxy refused the upgrade or took longer than the happy-eyeballs timeout, the TCP half won: curl exited 0 with
`200 v2` over a direct connection, the local resolver was given the target's name, and nothing was said (EXT-269). A user who names
a proxy and gets a direct connection has lost what the proxy was for (ADR-1546).

The run's connection cache is shared by the option groups `--next` separates (ADR-0285) and compared nothing that an extension
replaces, so a QUIC connection opened directly by one group could serve a later group that gave `--masque` or `--wireguard`.

## Decision

- **TCP is refused.** The hook gives the transfer a `TcpRefusingConnector`: every TCP connect fails with exit 7 before a name is
  looked up or a socket opened, saying `--masque carries only UDP, such as HTTP/3, so no TCP connection to <host> port <port> is
  opened`. This covers the TCP half of `--http3`, any transfer without HTTP/3 and a redirect to `http://`. It mirrors `--ssh-jump`,
  which carries only TCP and refuses UDP (ADR-1167). Leaving plain TCP transfers direct with only a line in the help was the
  alternative; it keeps the same silent leak for a user who forgets `--http3-only`.
- **The proxy's reason is what the user reads.** `ConnectResult.RefusedBeforeOpening` marks a connect the connector refused before
  opening anything. When the TCP half of the `--http3` race is refused that way, the race waits for QUIC and returns QUIC's result as
  it is, such as `MASQUE proxy refused the connect-udp upgrade with status 407`. Curl's own connector never gives such a result for
  TCP, so curl's race is unchanged.
- **No second proxy for HTTP/3.** Curl tunnels QUIC through an HTTP proxy with its own CONNECT-UDP, which would replace the MASQUE
  tunnel, so QUIC with both is refused with exit 7. The extended UDP protocols keep using the MASQUE tunnel (ADR-1546).
- **The pool compares the tunnel.** `OptionGroupConnectionSettings.ExtensionConnection` holds the activated connection hook's option
  and value (`ConnectionHooks.Identity`), so a connection is reused only between groups that gave the same one.

## Consequences

- A command line that used `--masque` with a TCP transfer now fails instead of connecting directly.
- An extension that makes a TCP request of its own under `--masque` is refused the same way once it goes through the hook (ADR-1815).
- CONNECT-IP needs an address, so its target's name is still looked up locally, as ADR-1153 says.
