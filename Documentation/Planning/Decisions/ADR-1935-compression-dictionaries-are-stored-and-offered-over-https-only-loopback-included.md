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

## Not covered

The hook adds its headers to the whole transfer, and curl's handler resends added headers on every redirect. So an
`https` request that `-L` follows to an `http` URL still carries the dictionary headers to that hop, and a `dcb` or
`dcz` answer to it is still decoded. Nothing is stored from it. Dropping them on that hop needs the handler to know
which headers are `https` only; that is a task of its own.
