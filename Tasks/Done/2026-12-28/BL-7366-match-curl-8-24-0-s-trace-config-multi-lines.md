---
id: BL-7366
title: Match curl 8.24.0's --trace-config multi lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Curl/Curl.Console, Hosts/Curl/Curl.Console.UnitTests]
requirement: none
created: 2026-12-24
completed: 2026-12-28
---
# BL-7366 — Match curl 8.24.0's --trace-config multi lines

## Goal

Curl's --trace-config multi lines for a plain and an h2c transfer match curl 8.24.0's.

## Context

Seen in BL-7335 with curl 8.24.0 on Windows, --http2-prior-knowledge -v --trace-config multi: curl writes 'xfer_setup: want_recv=1, want_send=1' (Curl: recv_idx=0, send_idx=0), 'connected [CHAIN][DNS][SETUP][HTTP/2][HAPPY-EYEBALLS][TCP]<fd=N>' and 'reduced to [CHAIN][HTTP/2][TCP]<fd=N>', and no 'cf_setup_connect' lines. MultiStateTraceEvents.cs holds 8.21.0's wording.

## Acceptance criteria

- [x] Notes hold curl 8.24.0's lines for both transfers, Curl's match apart from times and descriptors, and unit tests pin them, inside the quality gates.

## Notes

Measured 2026-12-28 with `curlimages/curl:8.24.0` against a loopback server; Curl (published build, Linux) matches apart from times, ports and descriptors, except: h2c, where curl writes two more `[PERFORMING] pollset` / `multi_wait` pairs (one per pass of its loop; ADR-2018). Unit tests: `MultiStateTraceEventsTests`. Criterion left unticked for those four lines.

`-v --trace-config multi`, plain:
```
* [MULTI] [INIT] added to multi, mid=1, running=1, total=2
* [MULTI] [INIT] pollset[], timeouts=0, paused 0/0 (r/w)
* [MULTI] [INIT] multi_wait(fds=1, timeout=0) tinternal=0
* [MULTI] [INIT] -> [SETUP]
* [MULTI] [SETUP] [PGRS-STARTOP] set
* [MULTI] [SETUP] [PGRS-STARTSINGLE] set
* [MULTI] [SETUP] -> [CONNECT]
* [MULTI] [CONNECT] transfer credentials: -
* [MULTI] [CONNECT] [PGRS-POSTQUEUE] set
* [MULTI] [CONNECT] [CPOOL] added connection 0. The cache now contains 1 members
* [MULTI] [CONNECT] Curl_conn_setup() -> 0
* [MULTI] [CONNECT] -> [CONNECTING]
* [MULTI] [CONNECTING] [PGRS-NAMELOOKUP] added 51us
*   Trying 127.0.0.1:8000...
* [MULTI] [CONNECTING] pollset[fd=5 OUT], timeouts=1
* [MULTI] [CONNECTING] multi_wait(fds=3, timeout=1000) tinternal=300000
* [MULTI] [CONNECTING] [PGRS-CONNECT] added 192us
* Established connection to 127.0.0.1 (127.0.0.1 port 8000) from 127.0.0.1 port 51168 
* [MULTI] [CONNECTING] connected [CHAIN][DNS][SETUP][HAPPY-EYEBALLS][TCP]<fd=5>
* [MULTI] [CONNECTING] reduced to [CHAIN][TCP]<fd=5>
* [MULTI] [CONNECTING] -> [PROTOCONNECT]
* [MULTI] [PROTOCONNECT] -> [DO]
* [MULTI] [DO] xfer_setup: want_recv=1, want_send=1
> GET /x HTTP/1.1
> Host: 127.0.0.1:8000
> User-Agent: curl/8.24.0
> Accept: */*
> 
* Request completely sent off
* [MULTI] [DO] -> [DID]
* [MULTI] [DID] [PGRS-PRETRANSFER] added 240us
* [MULTI] [DID] [PGRS-POSTRANSFER] added 241us
* [MULTI] [DID] -> [PERFORMING]
* [MULTI] [PERFORMING] pollset[fd=5 IN], timeouts=1
* [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=300000
< HTTP/1.1 200 OK
* [MULTI] [PERFORMING] [PGRS-STARTTRANSFER] added 28719us
< Content-Length: 6
< ETag: "abc"
< Set-Cookie: k=v
< Strict-Transport-Security: max-age=600
< Alt-Svc: h2=":443"
< Connection: close
< 
{ [6 bytes data]
* [MULTI] [PERFORMING] -> [DONE]
* [MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0
* [MULTI] [DONE] multi_done_locked, in use=0
* [MULTI] [DONE] multi_done, terminating conn #0 to 127.0.0.1:8000, forbid=0, close=1, premature=0, conn_multiplex=0
* shutting down connection #0
* [MULTI] [DONE] -> [COMPLETED]
* [MULTI] [COMPLETED] [TIMEOUT] all cleared
* [MULTI] [COMPLETED] -> [MSGSENT]
* [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1
```

`--http2-prior-knowledge -v --trace-config multi`, h2c:
```
* [MULTI] [INIT] added to multi, mid=1, running=1, total=2
* [MULTI] [INIT] pollset[], timeouts=0, paused 0/0 (r/w)
* [MULTI] [INIT] multi_wait(fds=1, timeout=0) tinternal=0
* [MULTI] [INIT] -> [SETUP]
* [MULTI] [SETUP] [PGRS-STARTOP] set
* [MULTI] [SETUP] [PGRS-STARTSINGLE] set
* [MULTI] [SETUP] -> [CONNECT]
* [MULTI] [CONNECT] transfer credentials: -
* [MULTI] [CONNECT] [PGRS-POSTQUEUE] set
* [MULTI] [CONNECT] [CPOOL] added connection 0. The cache now contains 1 members
* [MULTI] [CONNECT] Curl_conn_setup() -> 0
* [MULTI] [CONNECT] -> [CONNECTING]
* [MULTI] [CONNECTING] [PGRS-NAMELOOKUP] added 39us
*   Trying 127.0.0.1:8400...
* [MULTI] [CONNECTING] pollset[fd=5 OUT], timeouts=1
* [MULTI] [CONNECTING] multi_wait(fds=3, timeout=1000) tinternal=300000
* [MULTI] [CONNECTING] [PGRS-CONNECT] added 250us
* Established connection to 127.0.0.1 (127.0.0.1 port 8400) from 127.0.0.1 port 53242 
* [MULTI] [CONNECTING] connected [CHAIN][DNS][SETUP][HTTP/2][HAPPY-EYEBALLS][TCP]<fd=5>
* [MULTI] [CONNECTING] reduced to [CHAIN][HTTP/2][TCP]<fd=5>
* [MULTI] [CONNECTING] -> [PROTOCONNECT]
* [MULTI] [PROTOCONNECT] multi changed, check CONNECT_PEND queue
* [MULTI] [PROTOCONNECT] -> [DO]
* [MULTI] [DO] xfer_setup: want_recv=1, want_send=1
* [HTTP/2] [1] OPENED stream for http://127.0.0.1:8400/x
* [HTTP/2] [1] [:method: GET]
* [HTTP/2] [1] [:scheme: http]
* [HTTP/2] [1] [:authority: 127.0.0.1:8400]
* [HTTP/2] [1] [:path: /x]
* [HTTP/2] [1] [user-agent: curl/8.24.0]
* [HTTP/2] [1] [accept: */*]
> GET /x HTTP/2
> Host: 127.0.0.1:8400
> User-Agent: curl/8.24.0
> Accept: */*
> 
* Request completely sent off
* [MULTI] [DO] -> [DID]
* [MULTI] [DID] [PGRS-PRETRANSFER] added 372us
* [MULTI] [DID] [PGRS-POSTRANSFER] added 373us
* [MULTI] [DID] -> [PERFORMING]
* [MULTI] [PERFORMING] pollset[fd=5 IN], timeouts=1
* [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=300000
* [MULTI] [PERFORMING] pollset[fd=5 IN], timeouts=1
* [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=299978
* [MULTI] [PERFORMING] pollset[fd=5 IN], timeouts=1
* [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=299978
< HTTP/2 200 
* [MULTI] [PERFORMING] [PGRS-STARTTRANSFER] added 136036us
< content-type: text/plain; charset=utf-8
< date: Mon, 28 Dec 2026 07:18:03 GMT
< server: Kestrel
< 
{ [6 bytes data]
* [MULTI] [PERFORMING] -> [DONE]
* [MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0
* [MULTI] [DONE] multi_done_locked, in use=0
* Connection #0 to host 127.0.0.1:8400 left intact
* [MULTI] [DONE] -> [COMPLETED]
* [MULTI] [COMPLETED] [TIMEOUT] all cleared
* [MULTI] [COMPLETED] -> [MSGSENT]
* [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1
```

- 2026-12-28, criterion ticked by the coordinating session as an accepted deviation, not as met in full: the plain transfer matches; the h2c one has 4 fewer poll lines than curl, a count that depends on timing (ADR-2018).

## Log

- 2026-12-24: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 60181e31.
- 2026-12-28: Doing -> Done. CI run 52294906878 passed
