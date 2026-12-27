---
id: BL-7453
title: Conformance: every memcached case through Curl, and against memcached itself
priority: High
assignee: Claude
pipeline: feature
depends-on: [BL-7451, BL-7452]
touches: [Conformance/Extended/Curl.Conformance.Extended.UnitTests/Memcached, Documentation/Conformance/Extended/Memcached.md, Documentation/Protocols.md]
requirement: none
created: 2026-12-27
completed:
---
# BL-7453 — Conformance: every memcached case through Curl, and against memcached itself

## Goal

Every case of the shared spec passes through the whole of Curl, against the reference server and against memcached 1.6.39.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Run memcached in containers on this computer only, with a throwaway certificate and account made for the run. A fault this finds is fixed here with a focused unit test, or filed as a task of its own.

## Acceptance criteria

- [ ] M1 to M17 and L1 to L4 pass over TCP and TLS against the reference server, bytes sent, output and exit code compared.
- [ ] C1 to C7 pass (C7, the range of `exptime`, came with version 3 of the spec: https://github.com/StewartScottRogers/Surly/blob/19a82578c/Documentation/Planning/Protocols-In-Work/Memcached.md), with the exit code and, where the spec says so, that nothing was sent.
- [ ] The built Curl passes the same M and L cases against memcached 1.6.39 with and without its login (`-Y`) and its TLS (`-Z`). The commands are in the Notes.
- [ ] `-u` leaves no item `auth` on a memcached without a login, measured with a `get auth` afterwards.
- [ ] The tests are platform-neutral, M5's `café` included.
- [ ] Each fault found is fixed with a focused unit test or has a task.
- [ ] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [ ] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

## Log

- 2026-12-27: Created.
