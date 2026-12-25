# ADR-1823: `--cert-status` refuses a stapled response more than four days old

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-0173 (decision 2, "no maximum age")

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7168 (STD-595).

## Context

ADR-0173 took a stapled OCSP response of any age while its `nextUpdate` was ahead. The fitness review measured curl 8.24.0 on Linux
taking one 3.9 days old and refusing one 4.1 days old. Measured again on 2026-12-23 with curl 8.24.0 on Windows (LibreSSL), `--cert-status`
over TLS 1.3, `nextUpdate` seven days ahead unless it is said to be missing:

| `thisUpdate` | Exit |
|---|---|
| 3 days ago, with or without `nextUpdate` | 0 |
| 4 days less 3 minutes ago | 0 |
| 4 days and 3 minutes ago | 91 `OCSP response has expired` |
| 5 days ago, with or without `nextUpdate` | 91 |
| 30 days ago | 91 |
| 5 days ago, status revoked | 91 `OCSP response has expired` |

## Decision

`OcspStapleVerifier.Verify` finds a response `Expired` when `thisUpdate` is more than four days before the time it is judged at. The five
minutes' leeway of the other two time checks does not apply. Schannel's revocation check has no such limit and stays as it was.

## Consequences

A server that staples a response for a week and renews it late is refused by `--cert-status`, `--doh-cert-status` and over HTTP/3, as by curl 8.24.0.