# ADR-2056: coap refuses credentials it has no field for

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7717, fitness finding EXT-351)

## Context

`coap` and `coaps` took `-u user:password`, left it out of the request and ended with exit 0, so a user could believe the
request was authenticated. CoAP has no user name or password (RFC 7252 section 6.1 gives its URLs no user information).

## Decision

`coap` and `coaps` end with exit 4, before anything is connected, when the transfer carries a user name or password,
whether `-u`, a netrc file or the URL gave it, or an `--oauth2-bearer` token. The message names where credentials come from.
This is what a `curl-proto-<scheme>` helper does with credentials it cannot pass on (ADR-1552).

## Consequences

A netrc file read with `--netrc` or `--netrc-optional` whose `default` entry matches every host stops `coap` too. Leave the
option out for these URLs. Other extended schemes that drop `-u` are not changed here.
