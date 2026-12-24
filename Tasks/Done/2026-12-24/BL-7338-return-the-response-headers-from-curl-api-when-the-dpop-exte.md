---
id: BL-7338
title: Return the response headers from Curl.Api when the dpop extension option is set
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api, Extended/Features/Dpop]
requirement: none
created: 2026-12-24
completed: 2026-12-24
---
# BL-7338 — Return the response headers from Curl.Api when the dpop extension option is set

## Goal

`CurlResponse.Headers` holds the response headers whatever extension options a request sets.

## Context

Surly's report of 2026-12-24 against v0.4.0-preview.31: `Documentation/Bug-Reports/2026-12-24T0844-Curl-bug-report.md` in the Surly repository, number 3. Reported, not measured here: with `ExtensionOptions = [new("dpop", "client.pem")]` the status and body are right and `Headers` is empty, on a 401 too, so a caller cannot read `WWW-Authenticate` or `DPoP-Nonce`.

## Acceptance criteria

- [x] `Headers` is filled with `dpop` set, for a 200, a 401 and the final answer after a nonce retry.
- [x] Every other extension option that wraps the HTTP exchange is checked the same way, and Notes lists them.
- [x] A focused unit test in each changed library's own `.UnitTests` project fails before the fix and passes after it (ADR-0482).
- [x] The built Curl is run against a local server the way the report does, after the last code change, on Windows and Linux.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

- 2026-12-24 (session lane 2). Reproduced with a program using Curl.Api and a loopback server: with `dpop` set, `Headers` was empty for a 200, a 401 and a nonce retry.
- Cause: a hook that holds a response back writes the whole head to the header output in one write; `Curl.Api`'s `ResponseHeaderCollector` took each write as one line. Fixed there, so it covers every such hook (commit subject `fix(api): BL-7338 ...`; no ADR needed). The Dpop library is unchanged.
- Extension hooks that wrap the HTTP exchange: they hold the head and were affected the same way: DPoP, delta download, segmented download, HTTP cache, Privacy Pass, record/replay, server-sent events. They pass curl's header output through and were not affected: checksum, compression dictionary, content digest, HAR, Sigstore, WebDAV sync and listing. Read from the code, only DPoP measured; all go through the one collector.
- After the last code change the program gave the headers for all three cases on Windows and on Linux (WSL Ubuntu, self-contained linux-x64 publish). Curl.Api.UnitTests 1152 passed, 2 skipped; Curl.Api 0 failing members.

## Log

- 2026-12-24: Created.
- 2026-12-24: Backlog -> Doing. Criteria at claim: 2494c2bb e617b62a 342a5f31 24bacccb c271975f.
- 2026-12-24: Doing -> Done. CI run 51654008242 passed
