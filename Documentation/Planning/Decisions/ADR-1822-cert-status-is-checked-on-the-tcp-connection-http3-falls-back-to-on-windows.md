# ADR-1822: `--cert-status` is checked on the TCP connection `--http3` falls back to on Windows

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-0795, ADR-1795
- **Amended by:** ADR-1840 (`--doh-cert-status`)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7232.

## Context

On Windows Curl checked `--cert-status` over HTTP/3 (ADR-1795) and ignored it over TCP, as curl's Schannel build does (ADR-0795).
A `--http3` transfer that fell back to TCP was therefore not checked, so anyone able to block UDP could switch the check off.
No Schannel curl has `--http3`; the curl to match is the official 8.24.0 Windows build on LibreSSL.

Measured with that build on 2026-12-23 against `openssl s_server -status_file` (TCP only, so QUIC is refused), a private root in
`--cacert`, and a leaf sent alone whose OCSP address nothing answers. The answers are the same with no other option,
`--ssl-no-revoke` and `--ssl-revoke-best-effort`:

| Staple | `--cert-status` | `--http3 --cert-status` | `--http3 --cert-status -k` |
|---|---|---|---|
| good | 0 | 0 | 56 `OCSP response verification failed` |
| revoked | 91 | 56 `SSL certificate revocation reason: (UNKNOWN) (-1)` | 56 `OCSP response verification failed` |
| none | 91 | 56 `No OCSP response received` | 56 `No OCSP response received` |

Exit 56 is the refused QUIC attempt's code with the TCP attempt's message, as ADR-1781 already has it. Under `-v` the message is
also written as a `*` line, after `SSL certificate status: revoked (1)` for a revoked staple.

## Decision

- On the Schannel build an option group with `--http3` or `--http3-only` (libcurl's `CURL_HTTP_VERSION_3` and `3ONLY`) has
  `--cert-status` checked over TCP as well (`TlsClientOptionsMapping.WithStatusCheckedUnderHttp3`). Every other group keeps ADR-0795.
- With `--cacert` the stapled status takes the place of Schannel's online revocation check on such a connection, as over QUIC and in
  the measured build. The chain of the Windows certificate stores keeps its online check, as over QUIC.
- The status is judged once the handshake is over, against the chain that verified, on this build too, so a good staple counts when the
  server sends its leaf alone. The refusal's text is written under `-v`.
- A pooled connection whose status was not checked is not reused by a group that has it checked.

## Consequences

- Blocking UDP no longer turns `--cert-status` off.
- With `--http3 --cert-status --cacert`, an intermediate's revocation is no longer looked up online over TCP. It never was over QUIC, and
  curl does not look it up.
- Without `--http3`, a transfer an `Alt-Svc` entry sends to HTTP/3 is checked over QUIC and, if it falls back to TCP on Windows, is not:
  over TCP that is what every Schannel curl does. `--http3` asks for the check on both.
- A revoked staple for a chain of the Windows stores keeps Schannel's own wording, as that revocation check runs first. This was not
  measured: the reference build trusts its own CA file, not those stores.
- `--doh-cert-status` is unchanged here (ADR-0849); ADR-1840 has it checked under `--http3` too.