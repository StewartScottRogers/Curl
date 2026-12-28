# ADR-1507: `TcpConnector` keeps the system resolver's second failed look-up, and no DoH one

- Status: Accepted
- Date: 2026-11-29
- Task: BL-6153
- Decided by Claude under Stewart's delegation

## Context

ADR-1505 measured that curl 8.22.0's threaded resolver build says `Negative DNS entry` from the third
transfer to a host and port that does not resolve, and left `TcpConnector`, which kept a failure only
for `DnsServerResolver` (ADR-0499), to BL-6153.

Measured again on 2026-11-29 on the reference build (Git for Windows ucrt64, curl 8.22.0, Schannel):

- Three or four `http://` transfers to a fresh `.invalid` name: the entry from the third on, for a
  direct connect, an HTTP forward proxy and a `-p` tunnel proxy, and across `--next` groups.
- `--doh-url` with a server answering NXDOMAIN: one A and one AAAA query in the whole run, and the
  entry from the **second** transfer on, for `http://` and `https://` URLs.
- `--doh-url` on a refused port: no entry; the second and third transfers look the name up again.

## Decision

- `TcpConnector` counts the failed look-ups of the system resolver (any resolver that is neither
  `DnsServerResolver` nor DoH) per host and port, case ignored, in its `DnsCache`, and keeps a
  negative entry from the second one. The count is shared by `--next` groups with the cache, and
  `DnsCache.Remove` and `Clear` reset it.
- A `DnsServerResolver` failure is still kept from the first one (ADR-0499). An exit 43 is not counted.
  (An IP address literal is never refused by `-4` or `-6` since BL-7501.)
- A DoH failure is still not kept. curl keeps one only when the DoH server answered, which
  `DohDnsResolver` does not tell `TcpConnector`; counting two, as for the system resolver, would
  match neither measured case. A follow-up task adds the distinction.

## Consequences

`-v` for repeated HTTP transfers to an unresolved host matches the reference build. This amends
ADR-0499's "the system resolver and DoH keep nothing" for the system resolver. `UdpDatagramConnector`
keeps its own count (ADR-1505), so a TFTP transfer and an HTTP transfer do not see each other's.
