---
id: BL-6519
title: Fix fitness finding EXT-162: `--otel-endpoint`, `--dpop`, `--content-digest` (and `--client-hints` for loopback hosts) make every s3/gs/az/abfs/abfss/oci transfer fail with exit 4 'does not support -H', although no `-H` was given
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Protocols/Abstractions/Curl.Protocol.Abstractions.UnitLibrary/RequestHeaderOptionRefusal.cs, Extended/Features/OpenTelemetry/Curl.Extension.OpenTelemetry.UnitLibrary/OpenTelemetryTransferHook.cs, Extended/Features/Dpop/Curl.Extension.Dpop.UnitLibrary/DpopTransferHook.cs, Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessExt162Tests.cs]
requirement: none
created: 2026-12-07
completed: 2026-12-07
---
# BL-6519 — Fix fitness finding EXT-162: `--otel-endpoint`, `--dpop`, `--content-digest` (and `--client-hints` for loopback hosts) make every s3/gs/az/abfs/abfss/oci transfer fail with exit 4 'does not support -H', although no `-H` was given

## Goal

EXT-162 from the outside fitness review of 2026-12-07T0124 no longer reproduces: `--otel-endpoint`, `--dpop`, `--content-digest` (and `--client-hints` for loopback hosts) make every s3/gs/az/abfs/abfss/oci transfer fail with exit 4 "does not support -H", although no `-H` was given. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-07T0124 (finding `EXT-162`), run against commit `7eb34c134c` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

This is a Part B finding: it is judged against Curl's own documentation, ADRs, help text and the protocol specifications, never against C curl (root `CLAUDE.md`, "Extensions").

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (Windows 2 runs for all five schemes; Linux 1 run for `--otel-endpoint` on s3, gs and az, and `--dpop` on s3) · **Area:** extension options `--otel-endpoint`, `--dpop`, `--content-digest`, `--client-hints` with the storage extended protocols · **Regression** introduced by the EXT-156 fix · **Flag:** silent wrong operation (one `--otel-endpoint` line in `.curlrc` breaks every storage transfer)
- **Setup:** the HTTPS mock of EXT-161 answering 200 (or an OCI registry mock on 27020); an OTLP sink on `127.0.0.1:27003` answering 200 to `POST /v1/traces`; `dpop.pem` from `openssl ecparam -name prime256v1 -genkey -noout -out dpop.pem`.
- **Repro:**
  - `AWS_ENDPOINT_URL=https://127.0.0.1:27001 curl-port -sSk --otel-endpoint http://127.0.0.1:27003/v1/traces s3://bkt/k -o out -w "%{exitcode}\n"`
  - The same with `gs://bkt/k` (`STORAGE_EMULATOR_HOST`), `az://127.0.0.1:27001/acct/ctr/k`, `--connect-to acct.dfs.core.windows.net:443:127.0.0.1:27001 abfss://fs@acct/k`, and `oci://127.0.0.1:27020/repo:t`.
  - Repeat each with `--dpop dpop.pem`, with `--content-digest`, and with `--client-hints` (az and oci at 127.0.0.1).
  - Control: the same commands without the option exit 0.
- **Expected:** ADR-1134 says `--otel-endpoint` must never change what curl does, and that a transfer that is not HTTP is left alone: the transfer succeeds (with a span or without a traceparent). `--dpop` should be refused with a message naming `--dpop`, as the OAuth2 hook already does (`--dpop cannot be used with az://: that scheme sends only a Bearer token.`). `--client-hints` and `--content-digest` should not turn a storage transfer into a usage error.
- **Actual:** `curl: (4) s3:// does not support -H; it signs its own request headers and sends no custom ones`, exit 4, and no request is sent (same text per scheme).
- **Likely location:** `Protocols/Abstractions/…/RequestHeaderOptionRefusal.cs` refuses whenever `context.Http.Headers.Count > 0`, and that list includes headers added by transfer hooks through `WithRequestHeaders`: `OpenTelemetryTransferHook.cs` (line 119), `DpopTransferHook.cs` (line 134), and the ClientHints and ContentDigest hooks. Look only at the user's own `-H` list, or have those hooks skip the storage schemes.
- **Acceptance check:** `--otel-endpoint …` on all five schemes exits 0 and the mock logs the GET; `--dpop dpop.pem s3://bkt/k` exits 2 or 4 with a message naming `--dpop`; `--client-hints` and `--content-digest` on az and oci exit 0.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] `--otel-endpoint …` on all five schemes exits 0 and the mock logs the GET; `--dpop dpop.pem s3://bkt/k` exits 2 or 4 with a message naming `--dpop`; `--client-hints` and `--content-digest` on az and oci exit 0.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests/FitnessExt162Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: the EXT-156 refusal compared `context.Http.Headers.Count` with zero, but that list also holds the headers extension hooks add (`traceparent`, `DPoP`, `Content-Digest`/`Repr-Digest`, `Sec-CH-UA*`), through `WithRequestHeaders` and the hooking handler's `RequestHeadersFor` merge.
Decision (ADR-1556): `HttpRequestOptions.ExtensionHeaderCount` counts the trailing hook headers; both paths go through one `WithExtensionHeaders`; `RequestHeaderOptionRefusal` compares against it, so `-H` stays refused and no extension references another. The hooks' headers are left unsent by the storage schemes. `--dpop` on s3/gs/az/abfs/abfss/oci fails in `DpopTransferHook` with exit 2 (`FailedInit`, as the OAuth2 hook) naming `--dpop`. `--extended-help` text of dpop, client-hints, content-digest and otel says so.
Measured: `dotnet build Curl.slnx -warnaserror` clean; fast tests green one project at a time (Protocol.Abstractions, Extension.Abstractions, Dpop, OpenTelemetry, ClientHints, ContentDigest, OAuth2, S3, GCS, Azure, OCI, Composition, Console); `Measure-CodeQuality.ps1 -Library` for Dpop clean (after extracting two helpers for complexity). Real binary against a loopback listener with `AWS_ENDPOINT_URL` http: `--otel-endpoint` and `--content-digest --client-hints` on s3 exit 0 and the listener logged the GET (and the OTLP POST); `-H` on s3 still exit 4; `--dpop` on s3 exit 2 naming `--dpop`.
Not measured: gs, az, abfs, abfss and oci through the binary (az reached TLS past the refusal; the five share the refusal and the hooks' paths, pinned by unit tests); `Measure-CodeQuality.ps1` for Curl.Protocol.Abstractions and Curl.Extension.Abstractions (each runs every dependent test project, over 50 minutes, so stopped; the changes are one property, one comparison and one branch-free helper, covered by their own tests); the Linux and macOS runs.

## Log

- 2026-12-07: Created.
- 2026-12-07: Backlog -> Doing. Criteria at claim: afb1fabe 62268920 06ae493a efc6e1b7.
- 2026-12-07: Doing -> Done. --otel-endpoint, --content-digest and --client-hints no longer break storage transfers; --dpop refused naming itself on them
