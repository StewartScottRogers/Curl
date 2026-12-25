# ADR-1828: A certificate check's own lookups go through the tunnel or are refused

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7238)
- Amends: [ADR-1156](ADR-1156-dane-extension-checks-tlsa-records-validated-from-the-root-with-dane.md) (how `--dane` reaches its resolver) and [ADR-1703](ADR-1703-certificate-checks-judge-the-tls-connections-to-a-dns-resolver-and-the-failure-names-the-option.md) (checks of a DNS resolver's server beside a tunnel)

## Context

`--dane` opened its own sockets, so with `--ssh-jump` the TLSA query, which holds the server's name, went straight to the resolver
from this machine (measured). `--wireguard` and `--masque` took the same path (read). `--dns-over-tls` and the other resolver options
beside `--ssh-jump` were never asked about the server, and nothing said so.

## Decision

- `IConnectionHook.OpensTunnel` says whether a hook takes the transfer off curl's own network path. It is true unless the hook
  reaches one endpoint only (`--npipe`, `--vm-socket`) or says not (`--quic-migrate`, which keeps curl's stream connector), so a new
  hook is treated as a tunnel until it says otherwise.
- Once its connectors exist, a host lends the certificate checks the tunnel (`CertificateCheckHooks.LookUpThroughTunnelOf`), and
  `--dane` makes every query through it. There is no direct attempt: a query the tunnel cannot carry gives no answer, which
  ADR-1156 already makes exit 60. A tunnel that leaves curl's datagram connector in place opens no channel for a check.
- An SSH channel carries no UDP. `DnssecQueryTransport` therefore asks over TCP when no UDP channel opens, not only after a
  truncated answer. Without a tunnel this also applies, and only adds an attempt.
- A `--doh-url` or `--dns-over-tls` server beside a tunnel is asked only for the tunnel server's own name, before the tunnel is
  open. A `--dane` lookup about that DNS server could only leave outside the tunnel, so it is refused. The transfer fails; naming the
  jump host by address avoids it.
- A kept `--doh-url` resolver is not shared between a transfer with a tunnel and one without when checks are active.
- The resolver options are documented as unused for server names under `--ssh-jump`, in their own help and in that of `--ssh-jump`,
  not refused: they still find the jump host. Under `--wireguard` they were already refused with exit 2, and the help now says so.

## Consequences

- With `--ssh-jump`, the `--dane` resolver must answer DNS over TCP and be reachable from the jump host. `127.0.0.1` means the jump
  host itself.
- The jump host's own name is still looked up outside the tunnel, as it must be.
