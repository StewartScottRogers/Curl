---
id: BL-6724
title: Curl.Api: a C# program can switch on every extension option (CurlRequest.ExtensionOptions) and CurlClient.Create wires the connection hooks
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Hosts/Api/Curl.Api/CurlRequest.cs, Hosts/Api/Curl.Api/CurlClient.cs]
requirement: none
created: 2026-12-11
completed:
---
# BL-6724 — Curl.Api: a C# program can switch on every extension option (CurlRequest.ExtensionOptions) and CurlClient.Create wires the connection hooks

## Goal

A C# program using Curl.Api can switch on any extension option that `curl --extended-help` lists (`--graphql`, `--checksum`, `--npipe`, `--sse` and the rest), with the same validation and exit codes as the command line, and the connection-hook extensions (npipe, vm-socket, wireguard, masque, ohttp-relay) work through `CurlClient.Create`.

## Context

Reported by the Surly book (Z:\repos\Surly\Documentation\Bug-Reports\2026-12-11T0530-Curl-bug-report.md, Surly commit b8455291); it blocks 43 of the book's 44 batch-18 C# recipes. Where to start: `CurlClient.ApplyExtensionOptions` (fills `ExtensionOptionValues` from `CurlRequest.Dns` only), `CurlClient.Create` (wires `ExtensionTransferHooksFor` only), and `Hosts/Curl/Curl.Console/CurlComposition.cs` (uses `ExtensionConnectionHookCatalogue`). curl-mcp's `curl` tool already accepts the options because it runs curl in process. Find the touched files with `git ls-files` and widen `touches` when claiming.

The report, verbatim:

> # Curl bug report, 2026-12-11 05:30
> 
> Found while writing the book's batch-18 C# recipes (ADR-0023: a console, C# and agent recipe for each of the 44 curl features with no URL scheme). Package: Surly.Curl.Api 0.4.0-preview.17 (Curl 3e981616e1) from nuget.org, net10.0, win-x64. Not filed before. The earlier report of this batch is 2026-12-10T2315 (BL-6716 to BL-6718).
> 
> | # | Area | Finding | Severity |
> |---|---|---|---|
> | 1 | Curl.Api | A C# program cannot switch on any of Curl's extension features that have options (`curl --extended-help`, "Schemes: none"): `CurlRequest` has no member for them, and connection hooks are not wired into Curl.Api at all | High: 44 book recipes, one per feature, cannot be written in C# |
> 
> ## 1. Curl.Api has no way to use the extension options
> 
> What the book's lanes found reading the package (16 tasks, 0427 to 0443, each re-checked by a second lane):
> 
> - `CurlRequest` (from `lib/net10.0/Curl.Api.xml`) has: Method, Url, Headers, EmptyHeaders, RemovedHeaders, Body, Debug, Http, Authentication, Ftp, Ssh, Mail, Tftp, Telnet, Rtsp, Dns, CustomRequest, ProtocolRecords, Network, Tls, Proxy, Progress. None carries `--graphql`, `--jsonrpc`, `--checksum`, `--npipe`, `--sse`, `--client-hints` or any other extension option.
> - Transfer hooks: `CurlClient.ApplyExtensionOptions` fills the request's `ExtensionOptionValues` from `CurlRequest.Dns` alone, so a hook such as `Curl.Extension.GraphQl.GraphQlTransferHook.ActivatedBy(ExtensionOptionValues)` is never switched on from C#.
> - Connection hooks: `ExtensionConnectionHookCatalogue`, where `--npipe`'s `NamedPipeConnectionHook` (and `--vm-socket`, `--wireguard`, `--masque`, `--ohttp-relay`) are registered, is used only by `Hosts/Curl/Curl.Console/CurlComposition.cs`. `CurlClient.Create` wires transfer hooks only (`ExtensionTransferHooksFor`).
> 
> The same options work on the command line and through curl-mcp's `curl` tool (it runs curl in process; each option was recognised there on 2026-12-11), so this gap is Curl.Api's alone.
> 
> Repro, a file-based C# program (`dotnet run graphql.cs`) against any HTTP server:
> 
> ```csharp
> #:package Surly.Curl.Api@0.4.0-preview.17
> using Curl.Api;
> 
> var request = new CurlRequest(HttpMethod.Post, "http://127.0.0.1:8080/graphql");
> // No member to set: --graphql "{ hello }", --graphql-variables, --graphql-operation.
> // The only way is to post hand-made JSON as Body, which is the program's own JSON, not the feature:
> // no variables handling, no error listing on stderr, no introspection.
> ```
> 
> Observed: no member, and no generic way (for example a list of extension option name and value pairs) to pass `--graphql`, `--checksum`, `--npipe` and the rest.
> 
> Expected, one of:
> 
> - a generic member, for example `CurlRequest.ExtensionOptions` (option name to value, as `curl --extended-help` lists them), that fills `ExtensionOptionValues` for transfer hooks and selects connection hooks, with the same validation and exit codes as the command line; or
> - typed members per feature, as `Http`, `Dns` and `Rtsp` are today.
> 
> And `CurlClient.Create` wiring the connection hooks, as the console's `CurlComposition` does.
> 
> Book tasks that wait on this: the 44 C# recipes of batch-18 (tasks 0427 to 0470), parked until a Curl.Api release has it. Once it ships, the book re-pins and writes them.
> 

## Acceptance criteria

- [ ] `CurlRequest` has a public member that takes extension options by their command-line name and value (as `curl --extended-help` lists them); an ADR records the shape chosen (generic map or typed members) and why.
- [ ] An option set through that member reaches `ExtensionOptionValues`, so a transfer hook such as `GraphQlTransferHook` is activated from C#; a unit test proves it for at least `--graphql`, `--checksum` and `--sse`.
- [ ] An unknown option name, a missing value, and an option the composition refuses give the same exit code and message as the command line, tested.
- [ ] `CurlClient.Create` wires `ExtensionConnectionHookCatalogue` as `CurlComposition` does; a unit test shows `--npipe` (or another connection hook) selected through Curl.Api.
- [ ] `CURL_EXTENSIONS=0` turns the options off through Curl.Api as it does on the command line.
- [ ] Curl.Api's XML doc comments and its README describe the member, with one example; `--ai-help` is unchanged (no command-line option changed).
- [ ] Curl.Api and Curl.Api.UnitLibrary stay at 100% line and branch coverage, complexity <= 10.
- [ ] After the fix reaches a green `master`, the next `v0.4.0-preview.N` is tagged and the surly session is told the tag and commit.

## Notes

## Log

- 2026-12-11: Created.
