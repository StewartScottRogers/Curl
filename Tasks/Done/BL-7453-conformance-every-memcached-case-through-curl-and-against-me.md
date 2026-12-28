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
completed: 2026-12-27
---
# BL-7453 — Conformance: every memcached case through Curl, and against memcached itself

## Goal

Every case of the shared spec passes through the whole of Curl, against the reference server and against memcached 1.6.39.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Run memcached in containers on this computer only, with a throwaway certificate and account made for the run. A fault this finds is fixed here with a focused unit test, or filed as a task of its own.

## Acceptance criteria

- [x] M1 to M17 and L1 to L4 pass over TCP and TLS against the reference server, bytes sent, output and exit code compared.
- [x] C1 to C7 pass (C7, the range of `exptime`, came with version 3 of the spec: https://github.com/StewartScottRogers/Surly/blob/19a82578c/Documentation/Planning/Protocols-In-Work/Memcached.md), with the exit code and, where the spec says so, that nothing was sent.
- [x] The built Curl passes the same M and L cases against memcached 1.6.39 with and without its login (`-Y`) and its TLS (`-Z`). The commands are in the Notes.
- [x] `-u` leaves no item `auth` on a memcached without a login, measured with a `get auth` afterwards.
- [x] The tests are platform-neutral, M5's `café` included.
- [x] Each fault found is fixed with a focused unit test or has a task.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Measured on 2026-12-27 on Windows with the native curl (`dotnet publish Hosts/Curl/Curl.Console -c Release -r win-x64`) against the official `memcached:1.6.39` image, which has TLS (`memcached -h` lists `-Z`), so nothing was built. Ports on 127.0.0.1 only; a certificate and the account `alice:s3cret` made for the run; containers removed by name afterwards.

    docker run -d --name lane7-mc   -p 127.0.0.1:27211:11211 -v <dir>:/run-files:ro memcached:1.6.39 memcached -vv
    docker run -d --name lane7-mcy  -p 127.0.0.1:27212:11211 ... memcached -vv -Y /run-files/auth
    docker run -d --name lane7-mcz  -p 127.0.0.1:27213:11211 ... memcached -vv -Z -o ssl_chain_cert=/run-files/cert.pem,ssl_key=/run-files/key.pem
    docker run -d --name lane7-mcyz -p 127.0.0.1:27214:11211 ... memcached -vv -Y /run-files/auth -Z -o ssl_chain_cert=...,ssl_key=...
    curl -q -sS [--cacert cert.pem] [-u alice:s3cret] memcached[s]://127.0.0.1|localhost:<port>/<path>   (each case of the spec's tables)

89 of 89 checks of exit code and output bytes passed: M1 to M17 on each of the four servers; L1 to L3 with `-Y` and `-Y -Z`; L4 without `-Y`, plain and TLS, with `get auth` answering exit 78 afterwards; C4; a 300,000-byte random file with `-T`, read back identical, and all 256 byte values with `--data-binary`; several URLs in one run. `-v` shows one connection reused for the second URL, plain and TLS. A 2,000,000-byte value is exit 8, `SERVER_ERROR object too large for cache`. No fault found.

Against the reference server: `MemcachedSpecificationCaseTests` (`Documentation/Conformance/Extended/Memcached.md`), expected bytes from the spec's tables, version 3. It passed with the extended conformance and console tests (1942 and 4081 passed).

Linux, measured the same day: curl published for `linux-x64` framework-dependent (`-p:PublishAot=false`, so **not the native binary**) from the same source, run in `mcr.microsoft.com/dotnet/runtime:10.0` (Ubuntu 24.04, .NET 10.0.16) against `memcached:1.6.39` containers on a private `docker network create --internal` network. The same script: **91 of 91 passed**, plain, `-Y`, `-Z` and `-Y -Z`, one connection reused. The two extra rows are `--cacert --cert --key` to a fifth server with `ssl_verify_mode=2,ssl_ca_cert=...` (`set` then `get`); without `--cert` that server gives exit 56. Nothing differed.

Not measured: macOS against real memcached; the native Linux binary; the 64 MiB upload limit against a real server (unit test only). The platform-neutral and build criteria are left for CI's Linux and whole-solution run.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 11964260 50a6d498 464ddda4 fa8d857c 06b7e36d 13854145 162f8b9f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52149492548 passed
