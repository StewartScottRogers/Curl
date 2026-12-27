# ADR-1984: WinLDAP carries a closed bind over a new connection, and waits 30 seconds for a silent one

- Status: Accepted
- Date: 2026-12-26
- Decision: Decided by Claude under Stewart's delegation (BL-7409)
- Amends: [ADR-1954](ADR-1954-winldap-s-text-for-a-closed-connection-follows-its-reconnect.md)

## Context

curl 8.24.0's Windows build was measured against a server on this computer that closed one connection once, or answered nothing.

| Server | curl |
| --- | --- |
| `ldap`: closes at the `-u` bind, serves the next connection | binds and searches there, exit 0 |
| `ldap`: closes at the `-u` bind, silent on the next | UnbindRequest after 30 s, 38 `Timeout` |
| `ldap`: closes at any rootDSE read or the first bind of a logon without `-u` | starts the logon again on a new connection |
| `ldaps`: closes at any of these | no reconnect: 38 `Unavailable` (`-u`), `Server Down` or `Unavailable` (logon) |
| silent at a `-u` bind from the start | `ldap`: 30 s for LDAPv3, 30 s for LDAPv2, UnbindRequest, `Timeout`; `ldaps`: 30 s once |
| closes at the search, silent at the rebind | 39 `Server Down` after 30 s, no UnbindRequest |
| silent at a rootDSE read or a search | waits past 2 minutes, `-m` not honoured |

## Decision

- The Windows build reconnects a bind over `ldap` once per session, and times each simple bind at 30 seconds with the transfer's `TimeProvider`.
- A silent rootDSE read or search is left unbounded, as curl's is, but Curl's `-m` still ends it.
- The OpenLDAP build (Linux) is unchanged.

## Consequences

- Not measured, so unchanged: a silent `--ntlm`, `--digest` or `--negotiate` bind, and a refused bind on the new connection (Curl retries it as LDAPv2).
- A logon that succeeds after a reconnect is pinned with a fake security package: the measuring server cannot seal a reply.
