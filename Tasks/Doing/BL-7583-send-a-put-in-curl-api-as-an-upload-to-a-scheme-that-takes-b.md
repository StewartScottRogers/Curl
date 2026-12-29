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
completed:
---
# BL-7583 — Send a PUT in Curl.Api as an upload to a scheme that takes both -d and -T

## Goal

A `CurlRequest` with `HttpMethod.Put` and a body does for `syslog://` what `-T` does on the command line: one message for each line.

## Context

Reported by the Surly book on 2026-12-29 (message 20261229T051528Z), seen with v0.4.0-preview.33 on Windows: a PUT with a body to a `syslog://` URL fails with `syslog:// does not support -X/--request`. A POST works and sends the body as one message, and Curl.Api offers no way to get what `-T` does.

Cause, read in the code: `CurlRequestOptions` uploads a body only for schemes whose body is an upload, and for an HTTP PUT. For an extension scheme that takes both `-d` and `-T` it posts the body and sets `PUT` as the custom request, which such a handler refuses. `ExtensionBodyParityTests` pins that today.

## Acceptance criteria

- [ ] For every extension scheme whose handler understands both `-d` and `-T`, a PUT with a body is an upload without a custom request, and a POST stays as it is. Notes list those schemes.
- [ ] A test sends three lines by PUT to `syslog://` over a fake connection and sees three messages; ExtensionBodyParityTests pins the rule for all schemes.
- [ ] A scheme that takes only `-d`, and every scheme of curl's own, behaves as before.
- [ ] Curl.Api's README and its XML documentation say what PUT does; Curl.Mcp and Libcurl are checked for the same gap.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: caa22edb fcff7378 abc3673e 8e9914b5 c271975f efc6e1b7.
