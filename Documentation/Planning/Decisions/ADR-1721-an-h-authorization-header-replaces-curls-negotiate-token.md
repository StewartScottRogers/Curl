# ADR-1721 — An -H Authorization value replaces curl's Negotiate token

- **Status:** Accepted
- **Date:** 2026-12-22

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6999 (STD-528).
Amends ADR-0272, which sent a Negotiate value beside the `-H` one from reading source.

## Context

The fitness review measured curl 8.24.0 on Linux against Apache with `mod_auth_gssapi`:
`--negotiate -u : -H "Authorization: x"` sends no `Negotiate` value and ends on the 401.
Measured here on 2026-12-22 against a loopback `401 Negotiate` with Git for Windows curl 8.22.0 and
Windows curl 8.23.0: with `-H "Authorization: x"` or `-H "Authorization:"`, `--negotiate` makes no
context before the request, writes no `Server auth using` line and sends one request;
`--anyauth` sends the request again after the 401, still with no token.

## Decision

On every platform, where an `-H` value names `Authorization` (one withheld from a redirect to
another host included), the HTTP handler sends the origin no Negotiate value and `-v` names no
Negotiate for it. With `--negotiate` alone nothing is asked of the authenticator before the
challenge, and the 401 is not answered with a request; the authenticator still reads the challenge,
for the line curl writes there. With `--anyauth` the request goes once more without a token.
Digest and NTLM still go beside the `-H` value, and `Proxy-Authorization` is unaffected.
