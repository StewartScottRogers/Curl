---
id: BL-7141
title: Measure and match curl when a forward proxy closes on every bare NTLM 407 under --proxy-anyauth
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.AuthorizationRetry.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7141 — Measure and match curl when a forward proxy closes on every bare NTLM 407 under --proxy-anyauth

## Goal

Curl does what curl does when a forward proxy answers every request with a bare `NTLM` 407 and `Connection: close` under `--proxy-anyauth`.

## Context

Found by BL-7108. Measured with Git for Windows curl 8.21.0 (Schannel; the official 8.24.0 build has no NTLM) and `Record-CurlExchange.ps1`: `--proxy-anyauth -U u:p -x` with every 407 `Proxy-Authenticate: NTLM`, `Connection: close`: curl sends no credential, then Type 1 on a new connection again and again (four seen, then the recorder ran out of connections and `-m 8` ended it), never writing the handshake failure. Curl's behaviour for this was not measured.

## Acceptance criteria

- [ ] Curl's behaviour is measured against this case and matched, or the difference recorded in `Documentation/Known-Upstream-Curl-Defects.md` (ADR-1611).


## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Deferred. Obsolete: ADR-1641 means --proxy-anyauth never picks NTLM; Curl matches curl 8.24.0 on this case (0 407 1 82 119)
