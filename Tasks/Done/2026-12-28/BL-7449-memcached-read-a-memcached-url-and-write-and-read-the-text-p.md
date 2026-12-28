---
id: BL-7449
title: Memcached: read a memcached URL and write and read the text protocol
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Url, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Wire, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Curl.Extended.Protocol.Memcached.UnitLibrary.csproj, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitTests/Url, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitTests/Wire, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitTests/Curl.Extended.Protocol.Memcached.UnitTests.csproj, Curl.slnx]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7449 — Memcached: read a memcached URL and write and read the text protocol

## Goal

A new library turns a memcached URL and its data into the exact request bytes the spec lists, and reads every reply.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Adds the project pair and its one line in `Curl.slnx`. No network and no registration yet. A value is read by its length, never by looking for `END` (case M7 stores one).

## Acceptance criteria

- [x] Unit tests pin the request bytes of M1 to M17 and what Curl prints for each reply.
- [x] `exptime` and `flags` are read with the ranges, defaults and commands of the spec; `gat` and `touch` without `exptime` are refused.
- [x] Every malformed URL the spec names is exit 3: unknown command or query key, a key given twice, a missing or extra part, a value out of range, and a cache key that is empty, over 250 bytes, or holds a space or a control character after decoding.
- [x] Each reply maps to the spec's exit code (78, 25, 67, 8 with the server's text, 56 for a cut-off reply), and a reply that cannot be read is 8. Replies that arrive one byte at a time read the same.
- [x] A line or a length in a reply cannot make Curl use memory without limit; the limit is in the ADR.
- [x] An ADR marked "Decided by Claude under Stewart's delegation" records what the spec leaves open.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Built in 0e2b9017ba: library Curl.Extended.Protocol.Memcached with `Url` and `Wire`, ADR-1999. Nothing is registered yet.
- 100% line and branch, 39 members, 0 failing. The test projects that reach the library (71) built with `-warnaserror`
  and passed, but for upstream case 1792 (an FTPS connect timeout) under three projects at once; it passed alone. Format clean.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 5939c54d ce31b2e3 7bce1382 47e80aff 46845dac f509df82 162f8b9f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52124561240 passed
