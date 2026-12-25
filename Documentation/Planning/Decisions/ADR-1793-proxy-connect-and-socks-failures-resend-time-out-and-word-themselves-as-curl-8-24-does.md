# ADR-1793 — Proxy CONNECT and SOCKS failures resend, time out and word themselves as curl 8.24.0 does

- **Status:** Accepted
- **Date:** 2026-12-23
- **Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"; BL-7044).

## Context

The outside fitness review's STD-554, 555, 558, 562 and 563, measured again on 2026-12-23 against the official
curl 8.24.0 Windows build with a PowerShell mock proxy.

## Decision

1. A `Content-Length` 407 body cut short is exit 56 `Proxy CONNECT aborted`; no redial with the answer.
2. A reset on a resent CONNECT is `Recv failure: ...`, unless the refusal gave its body no length, where it stays
   `Proxy CONNECT aborted` (STD-494). Curl tells a proxy that already closed from one that reset by the bytes it
   buffered; this port reads a byte at a time, so the refusal's framing stands in for that. Known difference: a
   refusal with no body length followed by a reset on a connection the proxy had not closed is worded aborted
   here and `Recv failure` by curl.
3. `--connect-timeout` passing while a CONNECT reply is awaited is `Proxy CONNECT aborted due to timeout`; `-m`
   keeps `Connection timed out after N milliseconds`, which a SOCKS handshake says for either.
4. SOCKS5 reads ten bytes of the CONNECT reply before judging it; a cut-short or unreadable reply is followed by
   `cannot complete SOCKS5 connection to <host>. (0)`, and a wrong version is named.
5. An empty authorization answer (`--proxy-anyauth` picking Negotiate with no ticket) sends the CONNECT once more
   with no `Proxy-Authorization`, as ADR-0232 does for a request. This replaces stopping after the first 407.
6. A Digest challenge SSPI refuses writes SSPI's status as a `schannel:` line; on a CONNECT the failure is
   `Failed sending CONNECT to proxy`, exit 94. The status for each refusal is the one measured; SSPI's answer to
   refusals not measured (two nonces, an unclosed quote) is assumed to be that of their neighbours.
