---
id: BL-7699
title: Re-measure Surl port entries 35 to 39 against curl 8.24.0 and fix what differs
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http, Transfer/Core]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7699 — Re-measure Surl port entries 35 to 39 against curl 8.24.0 and fix what differs

## Goal

Resumed PUT, --raw output, -d with -C, a bad CONNECT answer and --no-clobber behave as curl 8.24.0 does, against a real server and not only the test stand-in.

## Context

Surl Documentation/Conformance/CurlPort/Port-Board-Handoff.md (sibling checkout ../Surl, or gh api repos/StewartScottRogers/Surl/contents/<path>), asked for by the Surly Cookbook Author on 2027-01-01. Surl measured port commit b2557fd against curl 8.21.0; Curl targets 8.24.0, which decides where they differ. The named upstream cases are already on PassingUpstreamCases.txt, but Surl ran them against its own surl server.

## Acceptance criteria

- [x] The Notes give, for each entry, what curl 8.24.0 and Curl each did, or why it could not be measured.
- [x] Every entry that differs is fixed with a focused unit test, or an ADR records why the difference stays.

## Notes

Measured 2027-01-01 with curl 8.24.0 (LibreSSL, `Get-ReferenceCurl.ps1`) and this branch's Curl, both against
`Record-CurlExchange.ps1`'s loopback TCP server (not surl). No entry differs, so no code changed. Surl compared
with curl 8.21.0; its entries 35, 37, 38 and 39 are behaviour curl changed after 8.21.0 (seen by comparing
the `tests/data` files at tags `curl-8_21_0` and `curl-8_24_0`).

- Entry 35 (resumed PUT: `-C 50`, `-C -`, and `--digest -x ... -C 2 -X GET` as 8.21.0's test1001): both exit 43,
  `curl: (43) HTTP upload cannot be resumed`, no request sent. Cases 1002, 2058, 2059 and 2060 use `-C` too in
  8.21.0 (not run one by one). 8.24.0's own test33 and test1041 expect this and are on `PassingUpstreamCases.txt`.
- Entry 36 (`--raw`): with `Transfer-Encoding: gobbledigook`, `Content-Length: 4` and the body `abcd\n`, both
  write all five bytes and exit 0. The "added" newline is a body byte past `Content-Length`; curl 8.24.0 writes
  it too. Pinned by `HttpResponseBodyFramingTests` ("--raw ignores Content-Length beside an unknown Transfer-Encoding").
- Entry 37 (`-d foobar -C 3`): both exit 43, same message, no request sent (test426, on the ratchet).
- Entry 38 (HTML answer to CONNECT): both exit 8, `curl: (8) Invalid response header`, same CONNECT bytes
  (test750, on the ratchet).
- Entry 39 (`--no-clobber` with `.1` to `.100` taken): both exit 0 and write `.101`. The limit of 100 is gone
  after 8.21.0; 8.24.0's test1683 sets `CURL_MAX_CLOBBER=100` on a debug build to get exit 23, and is on the ratchet.

Stopped 2027-01-01 at the factory's close. Its commits reached GitHub with the factory-close push and have not been through CI. Next: close it when a green CI run covers it (DarkFactory/SessionLanes/Handover.md).

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ebd72390 24a62064.
- 2027-01-01: Doing -> Done. Measured, no entry differs, no code changed; covered by green CI run 53177861323.
