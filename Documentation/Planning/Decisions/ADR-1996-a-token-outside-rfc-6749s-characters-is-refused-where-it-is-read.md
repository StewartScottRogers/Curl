# ADR-1996: a token outside RFC 6749's characters is refused where it is read

- Status: Accepted
- Date: 2026-12-27
- Task: BL-7462

Decided by Claude under Stewart's delegation.

## Context

The OAuth2 extension wrote the endpoint's `access_token` into the `Authorization` header as it came. A CR LF in it added
headers, or a second request, to the transfer (fitness finding EXT-304). The device flow wrote the server's `user_code` and
verification URIs to the terminal raw (EXT-314).

## Decision

- `access_token` and `refresh_token` may hold only `VSCHAR` (space to tilde; RFC 6749 appendix A.12 and A.17). The token
  response parser refuses any other, so no flow and no refresh takes one: exit 8, naming the member and never the token.
- A cache entry holding one, written by an older build, reads as not cached, so the flow asks the endpoint again.
- Both readers are the only sources of a token, so the header writer checks nothing itself.
- `token_type` is only compared with `Bearer` or `DPoP`, never sent. `scope` is sent form-encoded, and a DPoP nonce inside
  the proof's JSON, so neither can add a line.
- Server text the device flow prints goes through `ServerTextEscaping.EscapeControlCharacters`, as error text already does
  (ADR-1861).

## Consequences

A server that issues tokens outside RFC 6749 is refused.

## Amendment, 2026-12-27 (BL-7512)

Every header or bearer token an extension adds is checked for CR, LF and NUL between the last hook and curl's handler, and around each request signer (`ExtensionHeaderRefusal`): the transfer fails with exit 8 and nothing is sent. A header the user gave is left as curl leaves it. One place, so a new extension is covered without asking.

Decided by Claude under Stewart's delegation.
