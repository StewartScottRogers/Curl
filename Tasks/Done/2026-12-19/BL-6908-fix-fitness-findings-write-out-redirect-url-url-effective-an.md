---
id: BL-6908
title: Fix fitness findings: write-out redirect_url, url_effective and filename_effective differ from curl 8.24.0 (STD-489, 490, 491)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpRedirectLocation.cs, CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-18
---
# BL-6908 - Fix fitness findings: write-out redirect_url, url_effective and filename_effective differ from curl 8.24.0 (STD-489, 490, 491)

## Goal

Findings STD-489, STD-490, STD-491 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-489: `%{redirect_url}` reports a `Location` from a 1xx response

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out · **Platform:** Windows, Linux
- **Server:** a mock answering `HTTP/1.1 103 Early\r\nLocation: /nowhere\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok`.
- **Repro:** `curl -sS -o o -w "[%{http_code} %{redirect_url}]" http://127.0.0.1:P/raw` (also `-w "%{json}"`).
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** `[200 ]`; `%{json}` has `"redirect_url":null`.
- **Actual:** `[200 http://127.0.0.1:P/nowhere]`. `-L` correctly does not follow; only the reported value is wrong.
- **Likely location:** `Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ResponseExchange.cs:72`: `HttpRedirectLocation.Find(context.Url, actedOn, …)` reads the 1xx head too.
- **Acceptance check:** the repro prints `[200 ]`.

### STD-490: `%{redirect_url}` and `%{url_effective}` rewrite Location values: unsupported schemes become `http://`, an uppercase scheme is normalized, fragment spaces become `%20`

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out, redirects · **Platform:** Windows, Linux
- **Server:** a mock answering `302` with a given `Location`.
- **Repro:** `curl -sS -w "[%{redirect_url}]" http://127.0.0.1:P/raw` with these Locations: (a) `mailto:x@y`, (b) `foo:bar@127.0.0.1:P2/echo`, (c) `HTTP://Ex%41mple.COM:80/a/../b?x y`, (d) `/p?a b#c d`. Also `-L -w "%{url_effective}"` with (d) pointing at an echo path.
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** (a) `[mailto:x@y]`, (b) `[foo:bar@127.0.0.1:P2/echo]`, (c) the value verbatim, (d) `[http://127.0.0.1:P/p?a+b#c+d]`; with `-L`, `%{url_effective}` ends `?a+b#c+d`.
- **Actual:** (a) `[http://y/]`, (b) `[http://127.0.0.1:P2/echo]`, (c) `[http://Ex%41mple.COM:80/b?x y]`, (d) `…#c%20d`, and with `-L` `…#c%20d`. `-L` on (a)/(b) correctly fails with exit 1 `Unsupported URL scheme`. A script that fetches `%{redirect_url}` would contact a host the server never named.
- **Likely location:** `HttpRedirectLocation.Find` (`Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/`) and the URL fragment encoder.
- **Acceptance check:** the repros print exactly the expected values.

### STD-491: a URL that fails to parse: `%{url_effective}` prints the raw URL and `%{filename_effective}` is empty

- **Severity:** Low · **Confidence:** Confirmed · **Area:** write-out · **Platform:** Windows, Linux
- **Repro:** `curl -sS -o o -w "[%{url_effective}|%{filename_effective}|%{url}]\n" "http://a b/"`; also `curl -sS --url-query "+a b=c" http://127.0.0.1:P/echo -w "[%{url_effective}]"`, and `-w "%{json}"`.
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0; System32 8.23.0 the same):** `curl: (3) URL rejected: Bad hostname` then `[|o|http://a b/]`; `%{json}` has `"filename_effective":"o","url_effective":null`; the `--url-query` case prints `[]`.
- **Actual:** `[http://a b/||http://a b/]`; `%{json}` has `"filename_effective":null,"url_effective":"http://a b/"`; the `--url-query` case prints `[http://127.0.0.1:P/echo?a b=c]`.
- **Likely location:** `CommandLine/Output/Curl.Output.UnitLibrary/WriteOutTransferInfo.cs` (url_effective and filename_effective for a URL rejected before the transfer).
- **Acceptance check:** the repro prints `[|o|http://a b/]`, and the `--url-query` case prints `[]`.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-489's acceptance check holds on the platforms it names.
- [x] STD-490's acceptance check holds on the platforms it names.
- [x] STD-491's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

BCL survey: no new universal primitive is needed; these are curl's own output and error texts, hand-built in the existing libraries. Platform-bound code stays behind its existing interface.

Measured 2026-12-18 with `curlimages/curl:8.24.0` (Docker) against a loopback mock (PowerShell listener, answering each request with the canned bytes); all three findings reproduced on the branch first.

- STD-489: a `103` head with `Location: /nowhere` then a `200` prints `[200 ]` and `"redirect_url":null`. Fixed by dropping `HttpRedirectLocation.InterimLocation` (the CGR-208 behaviour of 8.22.0, now gone from curl); `Cgr208Tests` re-pinned.
- STD-490: a `Location` with a space in it keeps its bytes as sent (`HTTP://Ex%41mple.COM:80/a/../b?x y`, `http://h/a b/..`), while one without still normalizes (`FILE:///x/../y` is `file:///y`, `http:/b` is `http://b/`, `http://2130706433/x` is `http://127.0.0.1/x`). `mailto:x@y` and `foo:bar@127.0.0.1:P/echo` print as sent: the cause was the credentials strip (`OriginUrlCredentials`, used by the tool's `-w` and by `CURLINFO_*`) treating `x@` as user information; it now strips only a URL with `//` after its scheme (`OriginUrlCredentials.WithoutCredentialsOf`, one rule for `Curl.Console` and `Libcurl`). A relative `Location` writes every space after its first `?` as `+`, the fragment's included (`/p?a b#c d` is `/p?a+b#c+d`, `/p#c d?e f` is `/p#c%20d?e+f`, `#a b` stays `%20`); `-L`'s `%{url_effective}` follows.
- STD-491: every exit 3 `URL rejected` and the `-G`/`--url-query` failure print `%{url_effective}` empty (`null` in `%{json}`), `%{filename_effective}` the `-o` name, `%{url}` as given; `--resolve` errors (49) also name the `-o` file. New `RunningTransferState.UrlWasRejected` and `TransferWriteOutVariables.EffectiveUrlWasNeverSet`. `CurlCommandRunnerUrlRejectionTests` (BL-3173, 8.22.0: URL as given) and `FilenameEffectiveOnUnsupportedSchemeTests.RunAsync_MalformedUrl_KeepsItsFilenameEffective` re-pinned. Not changed: with `--url-query` on an unparsable URL curl 8.24.0 prints `%{url}` without the query, Curl still appends it (outside the finding).
- Nothing depends on the platform: the file drive-letter branch of `Resolve` is untouched. Tests added in `FitnessStd490Tests`, `FitnessStd489To491Tests`, `OriginUrlCredentialsTests` and `TransferWriteOutVariablesJsonTests`.

## Log

- 2026-12-18: Created.
- 2026-12-18: Backlog -> Doing. Criteria at claim: 5ec4d8b3 e3b48d64 cc281700 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-18: Doing -> Done. write-out redirect_url ignores 1xx Location, keeps authority-less and spaced Locations as sent, plus-encodes the fragment after a query; a rejected URL prints no url_effective and names the -o file, as curl 8.24.0
