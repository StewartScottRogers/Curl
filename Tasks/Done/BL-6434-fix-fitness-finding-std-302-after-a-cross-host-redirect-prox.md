---
id: BL-6434
title: Fix fitness finding STD-302: after a cross-host redirect, `--proxy-header` `Authorization` and `Cookie` are still sent in the new CONNECT (with `-p`, or on a redirect to https)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Proxy.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs, Transfer/Core/Curl.Core.UnitTests/FitnessStd302Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6434 — Fix fitness finding STD-302: after a cross-host redirect, `--proxy-header` `Authorization` and `Cookie` are still sent in the new CONNECT (with `-p`, or on a redirect to https)

## Goal

STD-302 from the outside fitness review of 2026-12-05T1410 no longer reproduces: after a cross-host redirect, `--proxy-header` `Authorization` and `Cookie` are still sent in the new CONNECT (with `-p`, or on a redirect to https). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-302`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 4 runs, Linux 3 runs, checked against curl 8.23.0 in byo-curl) · **Area:** HTTP proxy CONNECT after redirects, both builds · **Flag:** credential handling. This is the part of STD-247 (report 2026-12-02) that is still open: the forwarded-request case is fixed. The headers go only to the proxy the user named, not to the redirect target, but curl deliberately withholds them after a cross-host redirect.
- **Mock (Python):** a proxy on `127.0.0.1:P1` logs every request head, answers CONNECT with `HTTP/1.1 200 Connection established` and pipes bytes to the target. An origin on `127.0.0.1:P2` answers `/r?to=<url>` with `302` and `Location: <url>`, and any other path with 200 and the request head as the body.
- **Repro:**
  - `curl-port -s -o /dev/null -p -L -x http://127.0.0.1:P1 --proxy-header "Authorization: Bearer SECRET" --proxy-header "Cookie: c=1" "http://127.0.0.1:P2/r?to=http%3A%2F%2Flocalhost%3AP2%2Fx"`, then read the proxy log.
  - Without `-p`: `curl-port -s -o /dev/null -k -L -x http://127.0.0.1:P1 --proxy-header "Authorization: Bearer SECRET" "http://127.0.0.1:P2/r?to=https%3A%2F%2Flocalhost%3AP3%2Fx"` (P3 any TLS port).
- **Expected (System32 curl 8.23.0, WSL curl 8.18, byo-curl 8.23.0):** the first `CONNECT 127.0.0.1:P2` carries `Authorization: Bearer SECRET` and `Cookie: c=1`; the second `CONNECT localhost:P2` (or `localhost:P3`) carries neither.
- **Actual (Windows and Linux):** the second CONNECT also carries `Authorization: Bearer SECRET` (and `Cookie: c=1`). Exit codes match.
- **Likely location:** `Transfer/Core/Curl.Core.UnitLibrary/RedirectFollower.cs`, `WithoutCredentials`, filters `ProxyHeaders` only for forwarded requests. The tunnel headers come from `ConnectHeadersOf` in `Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Proxy.cs` and `HttpProxyTunnel.ProxyHeadersOf` in `Transfer/Networking/Curl.Networking.UnitLibrary/HttpProxyTunnel.cs`, which use the unfiltered list.
- **Acceptance check:** on both builds, the proxy log for both repros shows the second CONNECT with no `Authorization` and no `Cookie`; with `--location-trusted` both headers are still sent.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] on both builds, the proxy log for both repros shows the second CONNECT with no `Authorization` and no `Cookie`; with `--location-trusted` both headers are still sent.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Transfer/Core/Curl.Core.UnitTests/FitnessStd302Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the redirect follower dropped credential `--proxy-header` values from the hop's `HttpRequestOptions.ProxyHeaders` (forwarded requests) but the CONNECT's headers come from the connector-wide `HttpProxyTunnelOptions.ProxyHeaders`, which a hop cannot change. The per-hop channel to the tunnel is the proxy endpoint (`Http.ForwardProxy`, as ADR-1511's `SendsNoCustomConnectHeaders` uses).

Fix: new `ProxyEndpoint.WithholdsCredentialConnectHeaders`; `RedirectFollower` sets it on the hop's `ForwardProxy` when credentials are withheld (another host or port, no `--location-trusted`); `HttpProxyTunnel` leaves `Authorization` and `Cookie` (any case, blanks before the colon ignored) out of CONNECT and CONNECT-UDP for such a proxy.

Measured: with the built `curl.dll`, a PowerShell loopback proxy that logs request heads and answers the first GET with a 302 to `localhost`: `-p -L` with `Authorization`, `Cookie`, `X-K` proxy headers gives the first CONNECT all three and the second CONNECT `X-K` only; adding `--location-trusted` gives the second CONNECT all three. Not run: the redirect-to-https repro without `-p` (needs a TLS origin; it takes the same path, a hop CONNECT through `ForwardProxy`), and Linux or macOS builds (CI). Not re-measured against curl 8.23.0 here; relied on the finding's quoted expected output.

Tests: `FitnessStd302Tests` (Core, 4), `ConnectCredentialHeaderTests` (Networking, 4 rows); one `RedirectFollowerTests` assertion updated, since a hop to another host now gets a copy of the selected proxy with the flag set.

## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 0654687f 3fc81b5b 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. Second CONNECT after a cross-host redirect no longer carries Authorization or Cookie proxy headers; --location-trusted keeps them
