---
id: BL-6734
title: Curl.Api: run an OpenAPI operation and a .http file from C# (CurlRequest.FromOpenApi, CurlRequest.FromHttpFile)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api]
requirement: none
created: 2026-12-11
completed:
---
# BL-6734 — Curl.Api: run an OpenAPI operation and a .http file from C# (CurlRequest.FromOpenApi, CurlRequest.FromHttpFile)

## Goal

A C# program can build the requests the console's --openapi and --http-file would send, through Curl.Api factory members that reuse the console's own expanders and raise the console's refusals as exceptions.

## Context

Reported by the Surly book against Curl.Api 0.4.0-preview.19 (Z:\repos\Surly\Documentation\Bug-Reports\2026-12-11T1720-Curl-bug-report.md, Surly commit cbbca5cd); the console twin verifies, so the gap is Curl.Api's. Related: ADR-1625 (ExtensionOptions), BL-6724, BL-6726. Narrow `touches` to the files changed when claiming.

The report's section, verbatim:

> ## 5 and 6. No way to run `--openapi` or `--http-file` from C#
> 
> Both are refused on a request, as ADR-1625 says: "option --openapi: rewrites the command line and cannot be set on a request" (and the same for `--http-file`). They are argument expanders, not transfer hooks. That leaves a C# program no way to use either feature; building each request by hand would test the program's own parser, not curl's. Asked, if Curl wants these in Curl.Api: for example `CurlRequest.FromOpenApi(description, operationId, server, parameters)` and `CurlRequest.FromHttpFile(path, environment)` returning the requests the console would send, with the console's refusals as exceptions. If not, a line in the Curl.Api docs saying so lets the book say it too.

## Acceptance criteria

- [ ] The goal above holds, proven by MSTest unit tests in Curl.Api.UnitTests (fakes, no network) that reproduce the report first.
- [ ] Behaviour, refusals and exit codes match the console; any design choice is recorded in an ADR.
- [ ] Curl.Api's XML docs and README describe the change with one example; `--ai-help` is unchanged unless a command-line option changed.
- [ ] Curl.Api stays at 100% line and branch coverage, complexity <= 10.
- [ ] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

## Log

- 2026-12-11: Created.
