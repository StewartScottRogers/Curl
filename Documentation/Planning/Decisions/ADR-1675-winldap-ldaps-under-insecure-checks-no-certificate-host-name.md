# ADR-1675: WinLDAP ldaps:// under -k does not check the certificate's host name

Status: Accepted. Decided by Claude under Stewart's delegation (BL-6973, STD-517). Withdraws BL-6881.

## Context

BL-6881 (STD-472) made the WinLDAP dialect refuse, under `-k`, a server certificate that does not
name the host, as the bind's `Server Down` (exit 38). It had no ADR. The fitness review of
2026-12-21T1902 withdrew STD-472. Measured on 2026-12-21 against `curlreview/openldap26:1` with a
self-signed certificate naming only `other.example`: with `-k`, the official curl 8.24.0 for Windows
(WinLDAP) and Windows' curl 8.23.0 bind and search `localhost`, `127.0.0.1` and `foo.localhost`
with `-u` and exit 0. Curl exited 38.

The exit 38 that STD-472 saw with `-k --resolve zz.example:P:127.0.0.1` comes from name resolution:
WinLDAP resolves the host itself and does not see `--resolve`.

## Decision

The LDAP handler judges no certificate. Under `-k` nothing about it is checked; without `-k` the
connector's handshake checks the chain and the host name as before (exit 60).

## Consequences

`-k` over `ldaps://` succeeds whatever host the certificate names. With `--resolve` naming a host
that does not otherwise resolve, Curl still differs from the Windows curl builds, which exit 38: it
connects to the given address. That is the same for plain `ldap://` and is not decided here; copying
it means WinLDAP's connection ignoring `--resolve`, never a certificate check.
