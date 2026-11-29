# ADR-1505: A UDP host's second failed look-up is kept as a negative DNS entry

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6140
- Decided by Claude under Stewart's delegation

## Context

BL-6140 recorded that curl 8.22.0 prints `Negative DNS entry` for the second transfer of
`curl -v tftp://nonexistent.invalid/a tftp://nonexistent.invalid/b`. Measured again on 2026-11-29 on the
reference build (Git for Windows ucrt64, curl 8.22.0, Schannel, threaded system resolver), and not so:

- The second transfer to a host and port that does not resolve repeats the first one's lines.
- The third and later ones print `Negative DNS entry`, `Could not resolve host: H` once,
  `Could not resolve: H:P`, `Could not resolve: H` and `closing connection #N`. Three runs with two
  kinds of fresh name agreed.
- The count is per host and port (another port starts again), ignores the host's case, follows a
  `--connect-to` mapping's destination, and applies to a SOCKS proxy's name (`Could not resolve proxy:`).
- A refused `.onion` name never becomes an entry.

curl 8.21.0 (mingw64) and the earlier BL-6140 note show the entry from the second transfer on.
ADR-0009 and ADR-0018 name the ucrt64 build as the reference when it is there. ADR-0499 measured two
transfers only, so its "the system resolver keeps nothing" holds for the second transfer, not the third.

## Decision

- `UdpDatagramConnector` counts the look-ups per host and port that answered no address, and fails an
  open from a negative entry, asking nothing, once there were two; once there was one through a
  `DnsServerResolver`, the c-ares path (ADR-0499). An exit 43 is not counted.
- `DatagramOpenResult` carries the unresolved destination (`UnresolvedHost`, `UnresolvedPort`) and
  `IsNegativeDnsCacheEntry`, so the TFTP handler writes curl's lines for the destination resolved.
- The same count applies on every platform: it is curl's own cache, and no OpenSSL build is available
  here to measure a difference.
- The entries are the connector's own, one connector per option group, and do not expire, as ADR-0499's
  do not. `TcpConnector` follows the same count in BL-6153.

## Consequences

`-v` for repeated TFTP transfers to an unresolved host matches the reference build. A `--next` group
starts its own count, and a TFTP transfer does not see an HTTP transfer's entry.
