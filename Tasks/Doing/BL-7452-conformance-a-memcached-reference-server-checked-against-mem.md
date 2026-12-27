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
completed:
---
# BL-7452 — Conformance: a memcached reference server, checked against memcached 1.6.39

## Goal

The extended conformance suite has a small memcached server that answers as memcached 1.6.39 does, measured.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Needs nothing from the client, so it is built at the same time. The Redis and Syslog folders of the same two projects are the model: written from the standard, not from the client's code. Run memcached 1.6.39 in a container on this computer only, with and without its login (`-Y`), and send it the raw request bytes of the spec with a PowerShell or C# script.

## Acceptance criteria

- [ ] The Notes hold what memcached 1.6.39 itself answers to the requests of M1 to M17 and L1 to L4, and the commands that measured it. Any case that differs from the spec is listed there and reported to the coordinating session, not settled here.
- [ ] The reference server gives the measured answers to all of them, over TCP and TLS, with and without a login, and records every byte it receives.
- [ ] It uses nothing of the memcached library.
- [ ] Its own tests are platform-neutral.
- [ ] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 3c9bd8a3 53005065 0645f917 bf9af975 162f8b9f 5b435bc9.
