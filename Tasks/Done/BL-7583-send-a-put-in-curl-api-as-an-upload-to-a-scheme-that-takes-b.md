---
id: BL-7583
title: Send a PUT in Curl.Api as an upload to a scheme that takes both -d and -T
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Hosts/Api/Curl.Api/Messages/CurlRequestOptions.cs, Hosts/Api/Curl.Api.UnitLibrary, Hosts/Api/Curl.Api.UnitTests]
requirement: none
created: 2026-12-28
completed: 2026-12-28
---
# BL-7583 — Send a PUT in Curl.Api as an upload to a scheme that takes both -d and -T

## Goal

A `CurlRequest` with `HttpMethod.Put` and a body does for `syslog://` what `-T` does on the command line: one message for each line.

## Context

Reported by the Surly book on 2026-12-29 (message 20261229T051528Z), seen with v0.4.0-preview.33 on Windows: a PUT with a body to a `syslog://` URL fails with `syslog:// does not support -X/--request`. A POST works and sends the body as one message, and Curl.Api offers no way to get what `-T` does.

Cause, read in the code: `CurlRequestOptions` uploads a body only for schemes whose body is an upload, and for an HTTP PUT. For an extension scheme that takes both `-d` and `-T` it posts the body and sets `PUT` as the custom request, which such a handler refuses. `ExtensionBodyParityTests` pins that today.

## Acceptance criteria

- [x] For every extension scheme whose handler understands both `-d` and `-T`, a PUT with a body is an upload without a custom request, and a POST stays as it is. Notes list those schemes.
- [x] A test sends three lines by PUT to `syslog://` over a fake connection and sees three messages; ExtensionBodyParityTests pins the rule for all schemes.
- [x] A scheme that takes only `-d`, and every scheme of curl's own, behaves as before.
- [x] Curl.Api's README and its XML documentation say what PUT does; Curl.Mcp and Libcurl are checked for the same gap.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- ADR-2033. `CurlRequestOptions` uploads a PUT body wherever the scheme takes `-T`; `UploadSchemes.UploadsWithPut` says which.
- Extension schemes that take both `-d` and `-T`, changed here (a PUT was `-d` with a refused `PUT`): `coap`, `coaps`,
  `memcached`, `memcacheds`, `socketio`, `socketios`, `syslog`, `syslogs`, `webtransport`.
- Take both and already uploaded every body (unchanged): `amqp`, `amqps`, `amqp1`, `amqp1s`, `az`, `abfs`, `abfss`, `gs`,
  `grpc`, `grpcs`, `kafka`, `kafkas`, `mqtt5`, `mqtt5s`, `mqtt5+ws`, `nats`, `natss`, `oci`, `redis`, `rediss`, `s3`,
  `signalr`, `signalrs`, `stomp`, `stomps`, `xmpp`, `xmpps`. `curl-proto` helper schemes are not registered ones, so a PUT
  already uploaded.
- Only `-d` (unchanged): `mcp`, `mcps`, `mcp+stdio`, `dns`. Only `-T`: `smb`, `smbs`.
- Libcurl: no gap, its caller sets `CURLOPT_UPLOAD` itself. Curl.Mcp: its typed tool sets the method as `-X` with `-d`
  does (ADR-0593), so a PUT there to `syslog://` is refused as `curl -X PUT -d` is; its `curl` tool takes `-T`. Unchanged.
- Curl.Api.UnitTests 1159 passed; Curl.Api gates 100/100, 0 failing. The only conformance project that references
  Curl.Api is Differential's integration tests: built, no fast tests.

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: caa22edb fcff7378 abc3673e 8e9914b5 c271975f efc6e1b7.
- 2026-12-28: Doing -> Done. CI run 52463176037 passed
