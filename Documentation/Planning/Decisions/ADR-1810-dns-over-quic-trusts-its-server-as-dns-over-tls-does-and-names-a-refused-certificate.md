# ADR-1810: `--dns-over-quic` trusts its server as `--dns-over-tls` does, and names a refused certificate

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7165, EXT-270)

## Context

`--dns-over-quic` judged its server's certificate with curl's default settings, whatever the transfer was given. `--cacert` did not
replace the public roots, so a DNS server the user had not chosen to trust was believed; `-k` did not turn the check off; and the
refusal said only `Could not resolve host`.

## Decision

- The DNS-over-QUIC server's certificate is verified with the transfer's `--cacert`, `--capath`, `-k` and `--ssl-no-revoke`, the
  settings `--dns-over-tls` and `--doh-url` use, through one function for both options.
- A refused certificate ends the lookup with `Could not resolve host: <host> (DNS-over-QUIC server certificate not trusted)`, exit 6,
  worded as Oblivious DoH's refusals are.

## Consequences

- A server trusted only by a public root is refused under `--cacert`, and one trusted only by the system store too.
- The proxy to the server keeps its own `--proxy-*` trust settings (ADR-1716).
