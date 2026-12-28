---
id: BL-7096
title: Exit 7, not 56, when a proxy cuts short a chunked 407 offering a scheme other than the Basic sent
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ProxyChallenge.cs]
requirement: none
created: 2026-12-22
completed: 2026-12-27
---
# BL-7096 — Exit 7, not 56, when a proxy cuts short a chunked 407 offering a scheme other than the Basic sent

## Goal

With `-U` credentials, a proxy that offers only another known scheme and cuts its chunked 407 body short ends with exit 7, as curl 8.24.0 does.

## Context

Measured 2026-12-22 while working BL-7003 with `curlimages/curl:8.24.0`: `curl -p -x http://127.0.0.1:P -U a:b` against a 407 with `Proxy-Authenticate: Digest realm="p", nonce="abc", qop="auth"`, `Transfer-Encoding: chunked`, `5\r\nhel` and a close gives exit 7; Curl gives exit 56 `Proxy CONNECT aborted`. The same with `Foo`, `NTLM` (not built into that curl) or no `Proxy-Authenticate` is exit 56 in both, and a bad chunk size is exit 56 in both. Read curl's `cf-h1-proxy.c` for the reason before pinning.

## Acceptance criteria

- [x] A unit test in `Curl.Networking.UnitTests` pins exit 7 for that reply and exit 56 for the same with `Foo`.
- [x] Changed libraries stay inside the four quality gates.

## Notes

Finished 2026-12-27 (session lane 3), measured with curl 8.24.0 on Windows and Linux. Exit 7 or 56 depends on what the 407 offers: `ProxyConnectClosure.Judge` decides it. The exit code matches for a chunked and a counted body, cut short or whole, offering Basic, Digest, `Foo` or nothing. Unit tests are in `TcpConnectorTests.ProxyConnectClosure.cs`.

## Log

- 2026-12-22: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 6fb52f45 aa16e487.
- 2026-12-27: Doing -> Done. CI run 52143921972 passed
