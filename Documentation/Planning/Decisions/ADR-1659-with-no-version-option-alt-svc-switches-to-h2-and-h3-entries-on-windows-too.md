# ADR-1659: With no version option, alt-svc switches to h2 and h3 entries on Windows too

- Status: Accepted
- Date: 2026-12-18
- Task: BL-6885 (STD-479)
- Decided by Claude under Stewart's delegation.
- Supersedes: ADR-1313 and ADR-1238 (their Windows answer); amends ADR-1309 (every platform again)
- Relates to: [ADR-0871](ADR-0871-windows-build-runs-http2.md), [ADR-0929](ADR-0929-windows-http2-options-keep-running-under-adr-0871-despite-cgr-040.md), [ADR-1282](ADR-1282-http3-and-http3-only-are-accepted-and-curl-v-lists-http3.md), [ADR-1641](ADR-1641-curl-and-the-gap-office-retarget-to-curl-8-24-0.md)

## Context

ADR-1313 let a transfer with no version option switch to `h1` alone on Windows, because the System32 curl
(8.22.0, Schannel) lists neither HTTP2 nor HTTP3, and libcurl's `url_set_conn_peer` allows `h2` and `h3`
only when the build has them. Since then Curl on Windows runs HTTP/2 (ADR-0871, kept by ADR-0929) and HTTP/3
(ADR-1282), and ADR-1641 retargeted Curl to curl 8.24.0, whose official Windows build (`curl-8.24.0_1-win64-mingw`)
has both. Finding STD-479 of the 2026-12-18 outside review: with Caddy answering `alt-svc: h3=":P"`, that build's
second run over the same `--alt-svc` file prints `%{http_version}` `3`; Curl on Windows printed `2` every
time although `--http3-only` worked.

## Decision

`AltSvcTransferCache.LookupOf` allows `h1`, `h2` and `h3` as destinations with no version option on every
platform, so a Windows transfer follows a cached `h3` or `h2` entry as the Linux one does. The `onWindows`
parameter of `AltSvcTransferCache.OpenAsync` and the `isWindows` parameter of `LookupOf` are removed, because
nothing differs by platform any more. Windows with a version option was already as elsewhere.

## Consequences

A script on Windows that relied on a cached `h2` or `h3` entry being ignored now moves to that version, as the
official 8.24.0 Windows build does. `Curl.Engine.UnitTests` pins the one answer on every platform.