# ADR-2033: A Curl.Api `PUT` to an extension scheme that takes `-T` is an upload

- Status: Accepted (2026-12-28, BL-7583)
- Decided by Claude under Stewart's delegation.

## Context

The Surly book reported that a `CurlRequest` with `HttpMethod.Put` and a body to `syslog://` failed with
`syslog:// does not support -X/--request`. ADR-1336 posted such a body and kept `PUT` as the custom request, which a
handler that does not understand `-X` refuses, and `Curl.Api` offered no other way to get what `-T` does.

## Decision

A `PUT` with a body that is not multipart is an upload, with no custom request, for every extension scheme whose
handler understands `-T`, as it already is for HTTP (ADR-1331). This replaces point 2 of ADR-1336 for `PUT` only: a
`POST`, or any other method, is unchanged, and so is a scheme that takes only `-d` (`mcp`, `mcps`, `mcp+stdio`, `dns`).

## Consequences

`coap`, `coaps`, `memcached`, `memcacheds`, `socketio`, `socketios`, `syslog`, `syslogs` and `webtransport` change;
the schemes `UploadSchemes` lists already uploaded every body. A new extension that takes both is added to
`UploadSchemes`, or `ExtensionBodyParityTests` fails.
