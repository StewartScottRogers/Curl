---
id: BL-6147
title: Label a pooled connection HTTP/2 only when it speaks HTTP/2, not because of --http2-prior-knowledge
priority: Normal
assignee: Claude
pipeline: direct
depends-on: []
touches: [Curl.Networking.UnitLibrary/PoolingConnector.cs, Curl.Networking.UnitTests/PoolingConnectorHttpVersionReuseTests.cs]
requirement: none
created: 2026-11-29
completed:
---
# BL-6147 — Label a pooled connection HTTP/2 only when it speaks HTTP/2, not because of --http2-prior-knowledge

## Goal

A pooled connection is recorded as speaking HTTP/2 only when it does: ALPN chose `h2`, or a
prior-knowledge group opened it straight to the origin over plain `http`. A later `--http1.1`
group can then reuse a forward-proxy or no-ALPN connection that the prior-knowledge group opened.

## Context

Found by the shift-end review of 2026-11-28 (ADR-0710). The type-design-analyzer and the
code-reviewer each found it on their own, in `e3ec942795...12e74e8dea`.

`Curl.Networking.UnitLibrary/PoolingConnector.cs:694`:

```csharp
private bool OpensAsHttp2(ConnectResult connect) =>
    connect.ApplicationProtocol == "h2" || ReusableHttpVersions == ReusableHttpVersions.Http2;
```

The value is stored in `PoolEntry.OpenedAsHttp2` (line 665) and feeds
`PoolEntry.HttpVersionSpoken`, which `CanCarry` (line 418) checks against the asking group's
`ReusableHttpVersions` (ADR-1491). The trouble is the second half of `OpensAsHttp2`. It reads
the connector's option, not the wire, so it is true for every connection a
`--http2-prior-knowledge` group opens. That includes:

- a forward HTTP proxy connection (`-x http://p`), which speaks HTTP/1.1 to the proxy;
- an `https` connection whose server agreed no ALPN protocol, which falls back to HTTP/1.1.

`MayMultiplex` (lines 414-416) already guards against both cases with
`!target.IsForwardProxy && target.Proxy is null`.

Example: `curl -x http://p:3128 --http2-prior-knowledge http://a/ --next -x http://p:3128 --http1.1 http://a/`.
Today the second transfer opens a new connection, so `%{num_connects}` is 1 and `%{conn_id}`
is new. Measure real curl 8.22.0 with `Record-CurlExchange.ps1` before pinning the result.

## Acceptance criteria

- [ ] `OpensAsHttp2` takes the `ConnectTarget`. It returns true for prior knowledge only when the target is plain `http`, not a forward proxy, has no proxy, and agreed no ALPN protocol; `"h2"` from ALPN still returns true.
- [ ] A test in `Curl.Networking.UnitTests` (beside `PoolingConnectorHttpVersionReuseTests`) shows an `--http1.1` group reusing a forward-proxy connection that a prior-knowledge group opened.
- [ ] A test shows an `https` connection with no ALPN protocol, opened under prior knowledge, carried for an `Http1` group.
- [ ] The existing prior-knowledge direct `http://` reuse tests still pass unchanged.
- [ ] Measured curl behaviour for the proxy case is recorded in the test's comment or an ADR-1491 addendum.
- [ ] `dotnet build` is clean, the fast tests pass, and `Curl.Networking.UnitLibrary` keeps 100% line and branch coverage.

## Notes

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: ad838010 6b9786c5 54f78a7d 7b456a1f a1825454 5e0b4f52.
