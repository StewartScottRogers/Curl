---
id: BL-6700
title: Fix fitness finding EXT-202: the OAuth2 token and device requests and the --otel-endpoint export ignore -x, HTTPS_PROXY and ALL_PROXY and connect directly
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Http/OAuth2HttpClient.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs, Extended/Abstractions/Curl.Extension.Abstractions.UnitLibrary/Connection, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2Configuration.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-11
---
# BL-6700 â€” Fix fitness finding EXT-202: the OAuth2 token and device requests and the --otel-endpoint export ignore -x, HTTPS_PROXY and ALL_PROXY and connect directly

## Goal

EXT-202 from the outside fitness review of 2026-12-10T2143 no longer reproduces: the OAuth2 token and device requests and the --otel-endpoint export ignore -x, HTTPS_PROXY and ALL_PROXY and connect directly. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T2143, run against commit `ff1554e1d3` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.23.0 (ADR-1528). Primary reference on Windows: System32 `curl.exe` 8.23.0 (Schannel); Linux: curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101` (WSL curl 8.18.0 for cross-checks). Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with the machine's curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows ×3, Linux ×3) · **Area:** `--oauth2-*`, `--otel-endpoint`
- **Security:** weakens security / silent wrong operation — traffic (including the client secret and telemetry) bypasses the proxy the user selected; behind a proxy-only network the token fetch fails and the export is silently lost.
- **Setup:** a plain-HTTP server on `127.0.0.1:27012` that logs each request line, used as the proxy.
- **Repro:**
  1. `curl -sS -x http://127.0.0.1:27012 --otel-endpoint http://otel.example:27096/v1/traces http://example.invalid/k4 -o o.txt`
  2. `curl -sS -x http://127.0.0.1:27012 --oauth2-client-credentials https://tok.example/token --oauth2-client-id pxn --oauth2-client-secret S http://example.invalid/echo`
  3. Control: `curl -sS -x http://127.0.0.1:27012 http://127.0.0.9:27096/loopcheck` is proxied (the proxy logs `GET http://127.0.0.9:27096/loopcheck`).
- **Expected:** ADR-1134 says the OTel export goes "through curl's own connector … through the proxy curl's options give": the proxy should log `POST http://otel.example:27096/v1/traces`. For OAuth2, ADR-1546 says no extended feature connects directly when a proxy is selected (storage schemes honour it per ADR-1297): the proxy should receive `CONNECT tok.example:443`.
- **Actual:** step 1: the proxy logs only `GET http://example.invalid/k4`; the export is attempted directly, fails silently, exit 0. Step 2: `curl: (6) Could not connect to tok.example: Could not resolve host: tok.example`, and the proxy receives nothing. With a reachable token endpoint (`https://127.0.0.1:27011/token`), the POST goes straight to it under both `-x` and `HTTPS_PROXY`.
- **Likely location:** `Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Http/OAuth2HttpClient.cs` and `Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/Otlp/OtlpHttpExporter.cs`: their `ConnectTarget` carries no proxy.
- **Acceptance check:** step 1's proxy logs `POST http://otel.example:27096/v1/traces`; step 2's proxy logs `CONNECT tok.example:443`; `--noproxy '*'` restores the direct connection.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test file and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] The finding's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482); it must not need `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- Reproduced in unit tests first: both clients built a `ConnectTarget` with no `Proxy`. Fix (ADR-1621, renumbered from 1612/1614/1619, which other lanes took):
  `Curl.Extension.Abstractions/Connection/ProxiedEndpointRoute` + `NoProxyList` route an extension's own endpoint through
  `ITransferContext.Proxy` unless `NoProxy` exempts its host: https tunnels, http goes to an HTTP/HTTPS proxy in absolute form
  (with Basic `Proxy-Authorization` when the proxy has a credential), SOCKS tunnels. OAuth2 and OTLP hooks pass the transfer's proxy.
- Coordinator request (after BL-6699, ADR-1613): with `--oauth2-client-secret`, a plain-http token or device endpoint that would go
  through a proxy whose host is not a loopback address now fails with exit 2 and the same "needs an https URL" message.
- Verified with the built Debug `curl.exe` and a PowerShell logging proxy on 127.0.0.1:27012: step 1 logs
  `POST http://otel.example:27096/v1/traces HTTP/1.1`, step 2 logs `CONNECT tok.example:443 HTTP/1.1`, `--noproxy '*'` connects
  directly (exit 6 resolving tok.example, nothing to the proxy), and `-x http://10.0.0.5:3128` with an http loopback token URL exits 2.
- Tests: Abstractions 177, OAuth2 262, OpenTelemetry 102 fast tests green. Quality: by the coordinator's instruction I stopped
  `Measure-CodeQuality.ps1 -Library` (it runs every consumer of Curl.Extension.Abstractions and takes hours) and used the narrower
  check: each library's own `.UnitTests` with `--collect:"Code Coverage;Format=cobertura"`. NoProxyList, ProxiedEndpointRoute,
  OAuth2HttpClient, OAuth2HttpRequestWriter, OAuth2Configuration, OAuth2TransferHook, OtlpHttpExporter and OpenTelemetryTransferHook
  are at 100% line and 100% branch; the highest complexity of a changed member is 10 (`ProxiedEndpointRoute.For`).
- `Curl.Conformance.Extended.UnitTests`: 1738 pass; 1 failure not from this change: `RequirementMatrixTests` reports
  `Amqp0:AMQP091-1.8.3.13-1 in Amqp0-Messaging.md` naming no test carrying [SpecRequirement] (another lane's AMQP matrix row).
- `NoProxyList` repeats the `oci://` handler's `HopNoProxyMatcher` (ADR-1290); OCI can switch to the shared one when it next changes.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 690bfec8 7a2e9792 06ae493a c271975f efc6e1b7.
- 2026-12-11: Doing -> Done. OAuth2 token/device requests and the OTLP export go through the transfer's proxy (ADR-1621); a client secret to a plain-http endpoint through a non-loopback proxy is refused with exit 2.
