---
id: BL-7452
title: Conformance: a memcached reference server, checked against memcached 1.6.39
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitLibrary/Memcached, Conformance/Extended/Curl.Conformance.Extended.UnitTests/Memcached/MemcachedReferenceServerTests.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7452 — Conformance: a memcached reference server, checked against memcached 1.6.39

## Goal

The extended conformance suite has a small memcached server that answers as memcached 1.6.39 does, measured.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Needs nothing from the client, so it is built at the same time. The Redis and Syslog folders of the same two projects are the model: written from the standard, not from the client's code. Run memcached 1.6.39 in a container on this computer only, with and without its login (`-Y`), and send it the raw request bytes of the spec with a PowerShell or C# script.

## Acceptance criteria

- [x] The Notes hold what memcached 1.6.39 itself answers to the requests of M1 to M17 and L1 to L4, and the commands that measured it. Any case that differs from the spec is listed there and reported to the coordinating session, not settled here.
- [x] The reference server gives the measured answers to all of them, over TCP and TLS, with and without a login, and records every byte it receives.
- [x] It uses nothing of the memcached library.
- [x] Its own tests are platform-neutral.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Measured on 2026-12-27 (lane 2): the official `memcached:1.6.39` image, ports bound to 127.0.0.1 only:
`docker run -d --rm --name lane2-mc -p 127.0.0.1:21211:11211 memcached:1.6.39`, and with `-v <authfile>:/auth:ro ... memcached -Y /auth`
(the file holds `alice:s3cret`). A PowerShell script wrote each request's raw bytes to a `TcpClient` and read the reply until it
paused. TLS was not measured against memcached: it changes no reply of the text protocol.

- **M1 to M17 answer byte for byte as the spec's table says**, on one connection. M5 and M6 as UTF-8 bytes. After M11,
  `get visits` gives `VALUE visits 0 2\r\n0 \r\nEND\r\n`.
- **L1 to L4 answer as the spec says.** L4: without `-Y`, `version` is `VERSION 1.6.39\r\n`, and a `set auth` stores an item.
- Before login, `get greeting` and `add k 0 0 5\r\nhello\r\n` sent as one write: each gets one `CLIENT_ERROR unauthenticated\r\n`.

Where memcached differs from the spec (reported to the coordinating session, not settled here):

1. Before login memcached sends only the last reply to the lines that arrive in one read. R11 (`add` before login) is
   `CLIENT_ERROR unauthenticated\r\n` **once**, not twice; twice only when the data line arrives in a later read. The same rule
   loses `version`'s reply when `version\r\nset auth 0 0 12\r\nalice s3cret\r\n` is one write: only `STORED\r\n` comes back.
2. R6, `set greeting 0 0 5\r\nhelloXX\r\n`: `CLIENT_ERROR bad data chunk\r\nERROR\r\n`; the spec gives the first line alone.
3. Not in the spec: a login whose data is not followed by `\r\n` is `CLIENT_ERROR bad command line termination\r\n`; the login
   looks at the first two words alone (`alice s3cret x` is `STORED`); flags above 4294967295 are taken and keep their low 32 bits.

R9 and R12 answer as the spec says.

The server is `Memcached/MemcachedReferenceServer.cs`; it sends its `unauthenticated` reply only when no other whole line came with the
refused one, which gives the measured one-reply-per-read answer. `stats` gives four of memcached's lines, not its ~90.

Proof: `dotnet build -warnaserror` of the solution (0 warnings, 0 errors) and its fast tests pass; `Measure-CodeQuality.ps1 -Library
Curl.Conformance.Extended.UnitLibrary` gives 100% line and branch, 0 failing members; format check clean. The measured replies are
pinned over fixed client bytes, and one curl run each over TCP and TLS logs in and reads the recorded bytes.

Exptime range, measured the same day (asked by the coordinating session): `set k 0 <e> 1`, `touch k <e>` and `gat <e> k` alike keep
the low 32 bits of `<e>`, signed. 2147483647 keeps the key; 2147483648, 4294967295, -2147483648 and 9223372036854775807 are accepted
and the key is then gone (`gat` still returns the value that once); 4294967296 and -2147483649 are accepted and the key stays.
9223372036854775808: `set` is `CLIENT_ERROR bad command line format\r\nERROR\r\n`; `touch` and `gat` are `CLIENT_ERROR invalid
exptime argument\r\n` and the key is unchanged. A stored 10: `incr` replies `11\r\n`; `decr` replies `9\r\n`, without a space, and
`get` then gives `VALUE k 0 2\r\n9 \r\nEND\r\n`.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 3c9bd8a3 53005065 0645f917 bf9af975 162f8b9f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52127477722 passed
