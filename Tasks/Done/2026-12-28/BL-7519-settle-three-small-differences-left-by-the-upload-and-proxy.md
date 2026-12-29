---
id: BL-7519
title: Settle three small differences left by the upload and proxy work
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.NegotiateProxy.cs, CommandLine/Cli/Curl.Cli.UnitLibrary/LibcurlSourceCode.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7519 — Settle three small differences left by the upload and proxy work

## Goal

Three small differences from curl 8.24.0 are gone.

## Context

Found by session lane 3 on 2026-12-27; the `touches` are a guess, so narrow or widen them first.

- `-U u:p` with `--proxy-header "Proxy-Authorization:"`, which takes the header out, does not give curl's result. BL-7474 works on `--proxy-header` over an HTTP/2 proxy.
- `%{num_headers}` after an opened tunnel whose server then sends nothing (exit 52): the two programs differ, one gives 0 and the other counts the tunnel's 2 or 3 headers.
- `--libcurl <file>` without a URL: curl writes the file, Curl does not. BL-7503 works on the file's content.

## Acceptance criteria

- [x] Each behaviour above is measured again on the current branch, and equals curl 8.24.0's on Windows and Linux, or the difference is explained in Notes.
- [x] A focused, deterministic and platform-neutral unit test in the changed library's own `.UnitTests` project pins each fix (ADR-0482).
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Measured 2026-12-28 against curl 8.24.0 (Windows LibreSSL build; Linux `i81b4u/byo-curl:8.24.0-2026121601`).

- `-U u:p` with `--proxy-header "Proxy-Authorization:"`: already equal on both platforms, with and without a tunnel. Nothing to change.
- `%{num_headers}` after an opened tunnel: curl counts the CONNECT reply's headers until a whole status line arrives (nothing, or `HTTP/1.1 200 O`), and 0 from then on. Curl counted 0 throughout; fixed.
- `--libcurl` without a URL: fixed by BL-7503.
- `--httpsig-*` lines: wider than reported. Curl wrote no `CURLOPT_HTTPSIG_*` line at all, nor curl's `CURLAUTH_NONE | 256UL` for `--httpsig-algo`, nor the partial source of a refused setup, and refused non-HTTP URLs that curl performs. Fixed. The Linux reference builds have no httpsig, so these are measured on Windows only; the code does not differ by platform.
- `--skip-existing`: a skipped transfer writes its setopts, no list and no `curl_easy_perform`; its list is printed with the next performed transfer's, and no `curl_easy_reset` follows it. Fixed; equal on both platforms.
- `--engine x` off Windows is a real difference (the OpenSSL reference has engine support and lists `rdrand`, `dynamic`): curl loads the engine only for a TLS connection, after TCP connects, so `http://` ignores it and a refused `https://` is exit 7, where Curl fails 53 or 66 before connecting. Filed as BL-7532. (BL-7532 was fixed the same day in 363336cf58.)
- Commits on work/dark-factory: 5f82fdda8f, 5d1bc261c1, 362c2e9507. The whole CI run 52296581827 passed before the last two rebases; Cli, Http, Console and Conformance tests passed again after the first of them.

## Log

- 2026-12-27: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: 702988af 93ec4497 c271975f.
- 2026-12-28: Doing -> Done. CI run 52313853732 passed
