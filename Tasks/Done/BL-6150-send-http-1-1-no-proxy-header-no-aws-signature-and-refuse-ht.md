---
id: BL-6150
title: Send HTTP/1.1, no --proxy-header, no AWS signature and refuse HTTP/0.9 for an ftp URL forwarded through a proxy, as curl does
priority: Low
assignee: Claude
pipeline: feature
depends-on: [BL-6142]
touches: [Curl.Engine.UnitLibrary/EngineTransferSettings.cs, Curl.Engine.UnitLibrary/HttpRequestOptionsMapping.cs, Curl.Console/EasyOptionsFromCommandLine.cs, Curl.Console.UnitTests/FtpHttpOnlyOptionsTests.cs, Curl.Console/CLAUDE.md]
requirement: none
created: 2026-11-29
completed: 2026-11-29
---
# BL-6150 — Send HTTP/1.1, no --proxy-header, no AWS signature and refuse HTTP/0.9 for an ftp URL forwarded through a proxy, as curl does

## Goal

An `ftp` URL forwarded through an HTTP proxy ignores `--http1.0`, `--proxy-header`, `--http0.9` and `--aws-sigv4`'s parameters, as curl ignores them.

## Context

curl's tool sets these HTTP options only for an `http` or `https` URL (ADR-1500, ADR-1502). Measured while doing BL-6142 (2026-11-29, Windows, real curl 8.22.0, `Record-CurlExchange.ps1`, `-x http://127.0.0.1:PORT ftp://example.test/f`):

- `--http1.0`: curl's request line says `HTTP/1.1`.
- `--proxy-header "X-P: 2"`: curl sends no `X-P`.
- `--http0.9` with the answer `junk\r\n`: curl exits 1; Curl writes the body and exits 0.
- `--aws-sigv4 aws:amz:r:s -u a:b`: curl sends nothing, exit 3, `curl: (3) aws-sigv4: region missing in parameters and hostname` (the auth method stays chosen, the parameters are not set); Curl signs the request and sends it.

`EngineTransferSettings.IgnoresFollowLocation` and `IgnoresEncodingRequests` are the pattern. Measure `--proxy-header` with `-p` too, since the CONNECT request carries those headers.

## Acceptance criteria

- [x] Each of the four command lines above sends and exits as real curl does.
- [x] Focused unit tests in `Curl.Console.UnitTests` pin each (ADR-0482).
- [x] `Measure-CodeQuality.ps1` reports no member this task changes or adds outside a gate.
- [x] `dotnet build` is clean and the fast tests pass.

## Notes

- Plan: one flag, `EngineTransferSettings.IgnoresHttpOnlyOptions`, set by `Curl.Console` for an `ftp` URL and read by `HttpRequestOptionsMapping` (ADR-1504). Done directly in this run, without the feature pipeline's subagents.
- Compared with `Record-CurlExchange.ps1` (2026-11-29, Windows, real curl 8.23.0, the `curl.exe` on PATH): the four command lines, and `--aws-sigv4 osc:osc2:r:s` against `ftp://svc.reg1.example.test/f`, give the same request, stdout, stderr and exit code, apart from the version number, signature and time.
- `--aws-sigv4`: curl does not drop the signing; it signs with the default `aws:amz`, taking region and service from the host name. So the flag turns a set value into `aws:amz`.
- `-p --proxy-header`: real curl sends no such line in the `ftp` URL's `CONNECT`, Curl still does. The `CONNECT` headers are built per option group, outside this task's files: filed as BL-6154.
- `touches` widened to `Curl.Console/CLAUDE.md`, whose redirect paragraph names the options left out for `ftp`; no task in Doing names it.
- `Measure-CodeQuality.ps1 -Library Curl.Engine.UnitLibrary,Curl.Console`: 0 failing members. Fast tests: 115 test projects passed.

## Log

- 2026-11-29: Created.
- 2026-11-29: Backlog -> Doing. Criteria at claim: 5a2963b5 a1887ea5 d08bff81 3d836d5e.
- 2026-11-29: Doing -> Done. A forwarded ftp URL ignores --http1.0, --proxy-header, --http0.9 and the --aws-sigv4 value, as curl does (ADR-1504)
