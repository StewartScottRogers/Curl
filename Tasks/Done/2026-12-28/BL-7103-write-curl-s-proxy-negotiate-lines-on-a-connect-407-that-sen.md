---
id: BL-7103
title: Write curl's proxy Negotiate lines on a CONNECT 407 that sent no token
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.HttpProxyTunnel.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-28
---
# BL-7103 — Write curl's proxy Negotiate lines on a CONNECT 407 that sent no token

## Goal

A CONNECT with --proxy-negotiate whose context made no token shows the -v lines curlimages/curl 8.24.0 shows.

## Context

Measured while doing BL-6998 with a mock proxy that answers 407 `Proxy-Authenticate: Negotiate`, `KRB5CCNAME` naming no cache, `-v -p --proxy-negotiate -U bob:x`. curl writes `CONNECT: no ALPN negotiated`, then the `gss_acquire_cred() failed: ...` line, then `Proxy auth using Negotiate`; on the 407 the gss line follows the `Proxy-Authenticate` line and there is no `Ignore 5 bytes of response-body`. The port writes the first gss line before `CONNECT: no ALPN negotiated`, the second after the whole head, and then the `Ignore` line. Exit code 7 and the error message match.

## Acceptance criteria

- [x] A unit test in Curl.Networking.UnitTests pins the order of those lines for a context that makes no token.

## Notes
- 2026-12-28, session lane 2: fixed. A mock proxy 407 with no cache: `-v` identical to curl 8.24.0 on Linux.

## Log

- 2026-12-22: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 8f798e09.
- 2026-12-28: Doing -> Done. CI run 52281117745 passed
