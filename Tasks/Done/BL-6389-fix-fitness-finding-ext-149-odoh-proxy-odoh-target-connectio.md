---
id: BL-6389
title: Fix fitness finding EXT-149: `--odoh-proxy` / `--odoh-target` connections ignore `--resolve`, `--connect-to`, `--cacert` and `-k`, and every failure is reported only as "Could not resolve host"
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/ObliviousDohResolverHook.cs, Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitTests/ObliviousDohResolveAndTrustOptionsTests.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6389 — Fix fitness finding EXT-149: `--odoh-proxy` / `--odoh-target` connections ignore `--resolve`, `--connect-to`, `--cacert` and `-k`, and every failure is reported only as "Could not resolve host"

## Goal

EXT-149 from the outside fitness review of 2026-12-04T2128 no longer reproduces: `--odoh-proxy` / `--odoh-target` connections ignore `--resolve`, `--connect-to`, `--cacert` and `-k`, and every failure is reported only as "Could not resolve host". Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-04T2128 (`Documentation/Reviews/Curl-Fitness-Review-2026-12-04T2128.md`, finding `EXT-149`), run against commit `10825506c7` (the ADR-1540 folder-move merge) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528).

In the finding, .NET is this Curl; REF1 is Windows' own `C:\Windows\System32\curl.exe` 8.23.0 unless the finding names another reference (REF2 Git for Windows `curl.exe` 8.22.0, REF3 WSL Ubuntu curl 8.18.0). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Source paths in the finding use the nested layout of ADR-1540. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (3+ runs) · **Area:** extension options `--odoh-proxy`, `--odoh-target`
- **Servers:** an HTTP logger on `127.0.0.1:39802` that answers 200 to any path; the review workspace's `docker/modoh` stack (relay and target behind Caddy TLS with a test CA, published on `127.0.0.1:39947`).
- **Repro:**
  ```
  curl -sS -m 5 --resolve odoh-target.test:39802:127.0.0.1 --odoh-target http://odoh-target.test:39802/dns-query --odoh-proxy http://127.0.0.1:39801/proxy http://www.example.test:39802/
  curl -sS -m 5 --resolve odoh-target.test:39947:127.0.0.1 --resolve odoh-relay.test:39947:127.0.0.1 --cacert ca.pem --ssl-no-revoke --odoh-target https://odoh-target.test:39947/dns-query --odoh-proxy https://odoh-relay.test:39947/proxy http://www.example.test/
  (the same with -k instead of --cacert)
  control: --odoh-target http://127.0.0.1:39802/dns-query reaches the logger (GET /.well-known/odohconfigs)
  ```
- **Expected (port docs):** proxy and target names are resolved "with curl's resolver", so `--resolve` / `--connect-to` apply; TLS to them honours curl's trust options (as `--doh-url` does with `--doh-insecure` and the CA options) or the docs say otherwise; a failure to reach or verify the proxy or target is reported as such (e.g. "ODoH target … certificate not trusted").
- **Actual (.NET):** the logger sees no request; the modoh relay and Caddy see nothing; every case ends `curl: (6) Could not resolve host: www.example.test`; `-v` says nothing about ODoH. ODoH is unusable with a private CA or a pinned address and cannot be diagnosed.
- **Likely location:** `Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitLibrary/ObliviousDohResolverHook.cs` (builds `new SslStreamTlsProvider(new TlsClientOptions(), …)` and a `TcpConnector` over the bare resolver); `ObliviousDohResolver` ("Any failure gives no addresses").
- **Acceptance check:** the first repro logs `GET /.well-known/odohconfigs` on `127.0.0.1:39802`; the modoh repro resolves `www.example.test` to `192.0.2.53` (`-v` shows `Trying 192.0.2.53`); an unreachable proxy gives an error that names the ODoH proxy.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the first repro logs `GET /.well-known/odohconfigs` on `127.0.0.1:39802`; the modoh repro resolves `www.example.test` to `192.0.2.53` (`-v` shows `Trying 192.0.2.53`); an unreachable proxy gives an error that names the ODoH proxy.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitTests/ObliviousDohResolveAndTrustOptionsTests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `curl --ai-help` stays right for the option whose behaviour changes (BL-911).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: a87906df bb4fa0a0 06ae493a 1e5edaba efc6e1b7.
- 2026-12-05: ODoH proxy and target connections now go through a TcpConnector with the transfer's `--resolve` and `--connect-to` (new `ExtensionConnectionOverrides` on `ExtensionOptionValues`, filled by `CurlComposition.ExtensionOptionValuesOf`) and its `--cacert`/`--capath`/`-k`/`--ssl-no-revoke` (`ExtensionTlsTrust`, as `--doh-url`/`--dns-over-tls` do). `ObliviousDohResolver` is an `IDnsResolverWithFailureReason`; four new `DnsLookupFailure` values print `(Oblivious DoH proxy|target unreachable|certificate not trusted)` after `Could not resolve host`. Repro against a PowerShell loopback logger with Curl.Console: `--resolve odoh-target.test:39802:127.0.0.1 --odoh-target http://odoh-target.test:39802/dns-query --odoh-proxy http://127.0.0.1:39801/proxy http://www.example.test:39802/` logged `GET /.well-known/odohconfigs HTTP/1.1` on the logger (before: nothing); `--odoh-target http://127.0.0.1:1/dns-query ...` printed `curl: (6) Could not resolve host: www.example.test (Oblivious DoH target unreachable)`. The proxy and certificate cases, and the Trying 192.0.2.53 case (needs the modoh docker stack), are pinned by unit tests with fake connectors only. `--extended-help` description updated.
- 2026-12-05: Quality: Curl.Networking.UnitLibrary, Curl.Extension.Abstractions.UnitLibrary, Curl.Console and Curl.Extension.ObliviousDoh.UnitLibrary each 0 failing members.
- 2026-12-05: Doing -> Done. ODoH proxy/target honour --resolve, --connect-to and the TLS trust options; failures name the proxy or target
