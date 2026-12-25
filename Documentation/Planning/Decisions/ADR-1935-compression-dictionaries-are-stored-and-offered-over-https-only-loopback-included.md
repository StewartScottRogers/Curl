# ADR-1935: compression dictionaries are stored and offered over https only, loopback included (BL-7339)

- Status: Accepted
- Date: 2026-12-24
- Decided by Claude under Stewart's delegation.

## Context

ADR-1154 had the `--compression-dictionary` hook take part in `http` and `https` transfers alike. RFC 9842 section 8
says compression dictionary transport MUST only be used in secure contexts (HTTPS). Surly reported it against
v0.4.0-preview.31: over `http` a dictionary was stored and then used.

## Decision

- A response is stored as a dictionary only when the URL it came from (the effective URL, after `-L`) is `https`.
- `Available-Dictionary`, `Dictionary-ID` and `Accept-Encoding: dcb, dcz` are added only to an `https` request.
- Loopback `http` (`localhost`, `127.0.0.1`, `::1`) is not an exception. The RFC names HTTPS, not the web platform's
  wider "potentially trustworthy origin", a command-line client has no page context to apply that to, and one rule
  with no address test is the simpler one.
- An `http` request still goes through the hook, so the `https` response a `-L` upgrade leads to is stored. Its
  request and body are as without the option.

## Redirects

The hook runs around the handler of each hop: `-L` builds every hop from the transfer as the command line gave it,
without what a hook added to the hop before. So an `https` request that `-L` follows to an `http` URL offers no
dictionary there, and a `dcb` or `dcz` answer on that hop is not decoded.

This corrects the section this ADR first had here, "Not covered", which said from a reading of the code that the
headers were carried to the `http` hop. Measured against a local server on Windows and Linux, they are not (BL-7343).
