---
id: BL-6733
title: Curl.Api: structured-fields' typed result reaches the response and its -v lines reach Debug; CurlRequest sets --log-level and --log-file
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api]
requirement: none
created: 2026-12-11
completed:
---
# BL-6733 — Curl.Api: structured-fields' typed result reaches the response and its -v lines reach Debug; CurlRequest sets --log-level and --log-file

## Goal

A C# program can read the structured-fields hook's typed output from the response and hear its -v info lines through CurlRequest.Debug, and can turn on curl's own diagnostic log (--log-level, --log-file) through a Curl.Api member writing the lines the console writes.

## Context

Reported by the Surly book against Curl.Api 0.4.0-preview.19 (Z:\repos\Surly\Documentation\Bug-Reports\2026-12-11T1720-Curl-bug-report.md, Surly commit cbbca5cd); the console twin verifies, so the gap is Curl.Api's. Related: ADR-1625 (ExtensionOptions), BL-6724, BL-6726. Narrow `touches` to the files changed when claiming.

The report's section, verbatim:

> ## 3. `structured-fields`: no way to read the typed result
> 
> `ExtensionOptions = [new("structured-fields", null)]` is accepted (status 200) against a server sending `Cache-Status: ExampleCache; hit; ttl=30` and `Priority: u=1, i`. But `CurlRequest.Debug` hears only the usual `Text`, `HeaderOut`, `HeaderIn` and `DataIn` pieces, with no `* Structured field` line, and neither `CurlResponse` (`StatusCode`, `ReasonPhrase`, `Version`, `Headers`, `Trailers`, `Info`, `Body`) nor `TransferInfo` has a member for the hook's output. Asked: the typed text on the response (a property, or the hook's `-w` values), and the hook's `-v` info lines through `Debug`.
> 
> ## 4. No member for the diagnostic log
> 
> `ExtensionOptions` with `log-level` or `log-file` throws `CurlException` 2 `FailedInit`, "option --log-level: is unknown": they are core options, not extension options, and no `CurlRequest` or `CurlClient` member sets them. `CurlRequest.Debug` is the `-v` trace (CURLOPT_DEBUGFUNCTION), a different feature. Asked: for example `CurlRequest.LogLevel` and `LogFile`, or a `CurlClient.Create` parameter, writing the lines the console writes.

## Acceptance criteria

- [ ] The goal above holds, proven by MSTest unit tests in Curl.Api.UnitTests (fakes, no network) that reproduce the report first.
- [ ] Behaviour, refusals and exit codes match the console; any design choice is recorded in an ADR.
- [ ] Curl.Api's XML docs and README describe the change with one example; `--ai-help` is unchanged unless a command-line option changed.
- [ ] Curl.Api stays at 100% line and branch coverage, complexity <= 10.
- [ ] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told.

## Notes

## Log

- 2026-12-11: Created.
