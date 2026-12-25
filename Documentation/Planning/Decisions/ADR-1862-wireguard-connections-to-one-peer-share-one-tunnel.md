# ADR-1862: WireGuard connections to one peer share one tunnel

- Status: Accepted
- Date: 2026-12-24
- Task: BL-7254
- Decided by Claude under Stewart's delegation (BL-7254)
- Amends [ADR-1159](ADR-1159-wireguard-extension-tunnels-each-connection-through-a-user-space-wireguard-peer.md),
  [ADR-1161](ADR-1161-wireguard-extension-resolves-host-names-by-dns-over-tcp-through-the-tunnel.md) and
  [ADR-1163](ADR-1163-wireguard-extension-carries-udp-and-quic-through-the-tunnel.md)

## Context

ADR-1159 gave each connection of a `--wireguard` run its own UDP socket and handshake. A WireGuard peer keeps one
endpoint and one current session for a public key, so a second handshake with the same key displaces the first.
Measured on 2026-12-24 against wireproxy 1.1.3, which runs wireguard-go: a passive `ftp://` download made two
handshakes and then stalled until `-m 40` ended it with exit 28 and no data, and a `-Z` run of four downloads made
four handshakes and took 13 seconds.

## Decision

- **One tunnel per peer, for the process.** `WireGuardSharedTunnels` keeps one tunnel for each private key, peer
  public key, preshared key and endpoint. The hosts activate the connection and resolver hooks afresh for each option
  group, so the tunnels belong to the process and not to a hook. Its key is a SHA-256 of those values, so no private
  key is kept in it. Connections that ask while the handshake runs wait for that handshake.
- **Ports.** Each TCP connection, UDP channel and DNS lookup takes a random local port no other holder has for that
  protocol (`WireGuardTunnelPort`). One loop reads the socket and hands each packet to the port it is addressed to. A
  port keeps at most 1024 unread packets, then drops, so a slow connection does not hold up the others.
- **Keys and counters.** All sends seal under one lock, so a counter is never used twice under one key.
- **Rekeying** (whitepaper sections 6.2 and 6.4). A timer sends an unanswered rekey initiation again every 5 seconds,
  18 times at most. A packet sent when the keys may seal no more waits for the new session; 128 wait at most, as in
  Linux's WireGuard, and one more drops the oldest. The response is confirmed at once with the waiting packets, or
  with a keepalive when none waits. When no response comes and a packet waits, the tunnel fails.
- **Failure.** A failed socket or rekey fails every connection in the tunnel with that error, zeroes the keys and
  closes the socket. The next connection opens a new tunnel. A datagram too large for the path fails its sender alone.
- **Closing.** A closed connection gives its port back once. A tunnel nothing holds stays open for Reject-After-Time
  (180 seconds), so a DNS lookup and the connection after it share a handshake; then it is closed. A handshake nothing
  waits for any more is stopped.

## Consequences

- A run makes one handshake with each peer, apart from rekeying, and a host name costs no second one.
- Two option groups that name the same keys and endpoint share a tunnel; the first one's `PersistentKeepalive` holds.
- Two curl processes with the same configuration at once still displace each other, as two WireGuard interfaces with
  one key do.
