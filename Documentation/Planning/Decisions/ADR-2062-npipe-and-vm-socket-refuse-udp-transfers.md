# ADR-2062: --npipe and --vm-socket refuse a UDP transfer (BL-7731)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

`--npipe` and `--vm-socket` replaced curl's stream connector and left its datagram connector, so tftp, coap, dns, syslog, webtransport and HTTP/3 sent datagrams to the URL's host over IP (finding EXT-358).

## Decision

Each hook supplies a datagram connector that refuses every socket with exit 7 and says the option carries a byte stream only, as `--ssh-jump` does (ADR-1167).

## Consequences

No datagram of a transfer leaves over IP under either option.
