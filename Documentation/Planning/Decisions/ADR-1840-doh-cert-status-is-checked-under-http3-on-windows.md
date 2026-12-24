# ADR-1840: `--doh-cert-status` is checked under `--http3` on Windows

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-0849, ADR-1822

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7251.

## Context

curl's Schannel build ignores `--doh-cert-status` (ADR-0849), and Curl ignored it on Windows whatever else was asked for. ADR-1822 has
`--cert-status` checked over TCP for a group with `--http3`, because no Schannel curl has that option: the curl to match is the official
8.24.0 Windows build on LibreSSL. The DoH server's status was left out.

Measured with that build on 2026-12-23 against a DoH server (nginx, HTTP/2 over TCP, `ssl_stapling_file`) whose certificate a private root
in `--cacert` signs, with `--doh-cert-status --ssl-no-revoke -k` and an `https` target:

| DoH server's staple | `--http3`, curl | `--http3`, Curl before | `--http3 --doh-insecure`, curl | `--http3 --doh-insecure`, Curl before |
|---|---|---|---|---|
| good | 0 | 0 | 6 | 0 |
| revoked | 6 | 0 | 6 | 0 |
| none | 6 | 0 | 6 | 0 |

Exit 6 is `Could not resolve host: foo.test`. An `http` target answers alike, and with `--http3-only` curl gives 6 in the same cells before
it tries the target. Without `--http3` that build gives the same answers, but there the curl to match is the Schannel one.

## Decision

- On the Schannel build an option group with `--http3` or `--http3-only` has `--doh-cert-status` checked on the DoH server's connections
  (`TlsClientOptionsMapping.DohOf`, through `WithStatusCheckedUnderHttp3`). Every other group keeps ADR-0849.
- As in ADR-1822, with `--cacert` the stapled status takes the place of Schannel's online revocation check on those connections.
- A kept DoH resolver is found by what its options ask of the DoH handshake too, so a connection whose status was not checked never serves a
  transfer that has it checked.

## Consequences

- A script on Windows that gives `--http3 --doh-cert-status` with a DoH server that staples nothing now fails with exit 6, as with curl.
- `--doh-cert-status` without `--http3` stays ignored on Windows, and Linux and macOS are unchanged.
