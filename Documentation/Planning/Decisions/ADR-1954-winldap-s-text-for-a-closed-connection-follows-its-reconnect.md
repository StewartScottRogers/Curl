# ADR-1954: WinLDAP's text for a closed LDAP connection follows its reconnect

- Status: Accepted
- Date: 2026-12-25
- Decision: Decided by Claude under Stewart's delegation (BL-7359)
- Amends: [ADR-0166](ADR-0166-ldap-is-hand-built-on-iconnection-and-answers-as-each-platforms-winldap-or-openldap-curl-build.md) (the Windows build's text for a
  server that closes)

## Context

The `Timeout` text pinned for a server that closes was measured against a server that went on listening and answered nothing on the next connection. curl 8.24.0's
Windows build was measured again on 2026-12-25 against a test server on this computer that closes at, or after, its nth request. WinLDAP opens a new connection when
it loses one, and its text depends on what the server does with that connection:

| Server closes | It then stops listening | It goes on listening and closes again |
| --- | --- | --- |
| instead of the `-u` bind's answer | 38 `Unavailable` | 38 `Unavailable` |
| after the `-u` bind's answer, or instead of the search's | 39 `Server Down` | 39 `Unavailable` |
| `ldaps` without `-u`, at the first two rootDSE reads | 38 `Server Down` | 38 `Server Down` |
| `ldaps` without `-u`, after the third read or at the bind | 38 `Unavailable` | 38 `Unavailable` |
| `ldap` without `-u`, at a rootDSE read | 38 `Unavailable` | 38 `Server Down` |

A server that goes on listening and answers nothing on the new connection gives `Timeout` (at the `-u` bind) or `Server Down` (at the search), after 30 seconds. A
server that closes only once lets curl finish: it binds again on the new connection and succeeds.

## Decision

- A bind the server closes on is `Unavailable`. `Timeout` stays for bytes that are not a BindResponse.
- A search the server closes on after a simple bind: connect again, bind and search. No connection is `Server Down`; a rebind that fails, or a second close, is
  `Unavailable`.
- A rootDSE read without `-u` that the server closes on is `Server Down` over `ldaps`. Over `ldap`, connect again: `Server Down` when
  the connection opens, else `Unavailable`, whether or not an earlier read was answered.

## Consequences

- Not reproduced, and filed as follow-up work: a bind or logon that carries on over the new connection, the 30-second waits against a silent server, and the one
  rootDSE read WinLDAP makes over `ldap` without `-u` where Curl makes three.
- A server that refuses the rebind was not measured; Curl prints `Unavailable` for it.
- Over `ldaps` with `-u`, a server that closes after the bind's answer and goes on listening gave `Unavailable` in some runs and `Server Down` in others
  (it depends on whether the search left before the close was seen); Curl prints `Unavailable`.
