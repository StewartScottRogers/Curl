---
id: BL-7450
title: Memcached: send one command for each memcached:// URL, registered
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Client, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/CLAUDE.md, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitLibrary/Internals.md, Extended/Protocols/Memcached/Curl.Extended.Protocol.Memcached.UnitTests/Client, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionCatalogue.cs, Extended/Composition/Curl.Extension.Composition.UnitLibrary/ExtensionDescriptionCatalogue.cs, Documentation/Protocols.md, README.md, Hosts/Curl/Curl.Console.UnitTests/MemcachedCommandLineTests.cs, Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/Memcached, Documentation/Conformance/Extended/CurlSurface-Transfer.md, Documentation/Conformance/Extended/CurlSurface-Transfer-Memcached.md, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionTests.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7450 — Memcached: send one command for each memcached:// URL, registered

## Goal

`curl memcached://host/get/key` prints the stored value, and every other command of the spec works over TCP.

## Context

Part of the memcached client Surly asked for on 2026-12-26 and Stewart approved for Curl on 2026-12-27 ("yes, build the Memcached client"). The spec, version 1, is shared with Surl's stand-in cache: https://github.com/StewartScottRogers/Surly/blob/485535349/Documentation/Planning/Protocols-In-Work/Memcached.md. Curl's half is its section "Curl: one command for each URL" and the cases M1 to M17, L1 to L4 and C1 to C6. The standard, memcached's protocol.txt (https://github.com/memcached/memcached/blob/1.6.39/doc/protocol.txt), wins over it. A fault or gap in the spec goes to Stewart through the coordinating session and is never settled in a task. Expected bytes come from the standard, the spec's tables and memcached itself, never from Surl. This is an extended protocol (ADR-0999, ADR-1177; root CLAUDE.md, "Extensions"); `Curl.Extended.Protocol.Redis.UnitLibrary` is the closest model, and the syslog tasks BL-7396 to BL-7400 show the steps. ADR numbers 1999 and 2000 are set aside for the memcached tasks: check that they are free.

Login and TLS are the next task. Until then `-u` must not be ignored in silence: refuse it. curl adds the name of a `-T` file to a URL that ends in `/`; here that is wanted, for `/set/` and the other storage commands (case C6). BL-7397 changed `UploadUrl.cs` for the opposite case.

## Acceptance criteria

- [x] Port 11211 by default; several URLs for one server in one run go over one connection, in order, and a test counts the connections.
- [x] A value is written exactly as stored, `-o` included; every other reply is a line that ends with a line feed; nothing is written to stdout on a failure.
- [x] `-d`, `-d ""`, `-T file` and `-T -` store the exact bytes. A pipe is read to its end first; more than 64 MiB is exit 55 with nothing sent.
- [x] C1, C2, C3, C5 and C6 give their exit codes with nothing sent.
- [x] Host not found is 6, refused 7, a connection that ends before the whole reply 56; each has a test.
- [x] `curl --extensions` lists it, and with `CURL_EXTENSIONS=0` the URL fails as an unsupported scheme does.
- [x] Help and `--ai-help`, `Documentation/Protocols.md` and the Protocols section of `README.md` name the scheme and its commands.
- [x] Changed libraries stay inside the four quality gates by `Measure-CodeQuality.ps1`.
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Built in 58427b1169 and the test commit after it: `Client`, registered for `memcached`, ADR-1999 and ADR-2000. `exptime` is
  held to signed 32 bits (memcached 1.6.39 measured).
- The list the criterion calls `curl --extensions` is `--extended-help` and `--ai-help extensions`; the bare
  `--extensions` is unknown by ADR-1008.
- `CurlCompositionTests.cs` was added to `touches`: it names every handler that takes the pooling connector.
- 100% line and branch, 57 members, 0 failing. The test projects that reach the library (71) built with
  `-warnaserror`; all passed once the two test fixes were in. Format clean. The whole solution was not built here.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 23c14f0a 4beb3336 1c3d510f d3b01621 446f48c5 25c40c0b 5a947f67 162f8b9f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52143921972 passed
