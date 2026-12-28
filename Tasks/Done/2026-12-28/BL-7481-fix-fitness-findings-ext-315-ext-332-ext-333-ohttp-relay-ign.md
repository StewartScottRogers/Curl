---
id: BL-7481
title: Fix fitness findings EXT-315, EXT-332, EXT-333: --ohttp-relay ignores -L, drops Set-Cookie and reports zero sizes
priority: Medium
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitLibrary/Relay/InnerRequest.cs, Extended/Features/ObliviousHttp/Curl.Extension.ObliviousHttp.UnitLibrary/Relay/InnerResponseOutput.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7481 — Fix fitness findings EXT-315, EXT-332, EXT-333: --ohttp-relay ignores -L, drops Set-Cookie and reports zero sizes

## Goal

EXT-315, EXT-332, EXT-333 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-315 [Medium] (new): `--ohttp-relay` silently ignores `-L`: a redirect ends with exit 0 and the redirect page as the download

- Confidence: Confirmed (Windows, repeated)
- Protocol/area: Oblivious HTTP
- Repro: `curl --ohttp-relay http://127.0.0.1:27304/relay --ohttp-keys keys.bin -i -L http://tgt.example/redir` against an OHTTP relay+gateway (RFC 9458, X25519/HKDF-SHA256/AES-128-GCM) whose encapsulated answer to `/redir` is `302`, `location: /final`, body `moved`.
- Expected: `/final` is requested through the relay, or `-L` is refused with exit 2 as `-I`, `-r`, `-T`, `-F`, `-z` and `--compressed` are.
- Actual: exit 0, output `HTTP/1.1 302` + `location: /final` + `moved`; the gateway sees one request. `-w '%{num_redirects} [%{redirect_url}]'` prints `0 []`, so a script cannot tell either. Nothing in the help says so.
- Likely location: `Curl.Extension.ObliviousHttp.UnitLibrary/Relay/InnerRequest.cs` (`ThrowIfNotRelayable`) and `InnerResponseOutput.cs` (result carries no redirect URL).
- Acceptance check: the gateway logs a second request for `/final`, or exit 2 naming `-L`.

### EXT-332 [Low] (new): `--ohttp-relay` drops `Set-Cookie`, so `-c` writes an empty jar with exit 0

- Confidence: Confirmed (Windows, three runs)
- Protocol/area: Oblivious HTTP, cookies
- Repro: with an OHTTP gateway whose inner response carries `set-cookie: k=v`: `curl --ohttp-relay http://127.0.0.1:27304/relay --ohttp-keys keys.bin -c jar.txt http://tgt.example/cookie`
- Expected: `jar.txt` holds `k=v` (`-b k=1` is sent in the inner request, so cookies are half supported), or `-c` is refused.
- Actual: exit 0, `jar.txt` holds only the Netscape header comments.
- Likely location: `Relay/InnerResponseOutput.cs`.
- Acceptance check: the jar contains a `tgt.example ... k v` line.

### EXT-333 [Low] (new): `-w` reports `size_download=0`, `size_header=0`, `http_version=0` for every Oblivious HTTP transfer

- Confidence: Confirmed (Windows, repeated)
- Protocol/area: Oblivious HTTP, write-out
- Repro: `curl --ohttp-relay http://127.0.0.1:27304/relay --ohttp-keys keys.bin -w '%{size_download} %{size_header} %{http_version}' -d x=1 http://tgt.example/a` against an OHTTP gateway answering 200 with a 9-byte body.
- Expected: `9`, the header byte count that `-D` writes, and a non-zero version.
- Actual: body `inner-ok`, then `0 0 0`.
- Likely location: `Relay/InnerResponseOutput.cs` `ResultOf` (report sets no sizes or version).
- Acceptance check: `%{size_download}` equals the number of body bytes written.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-315's acceptance check holds on the platforms it names.
- [x] EXT-332's acceptance check holds on the platforms it names.
- [x] EXT-333's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- GitHub check 52221913645 passed (all jobs, gates included).
- -L is refused (exit 2); %{redirect_url} reports where a 3xx pointed. -c is refused too, so no jar cookie reaches the relay or the keys' server; EXT-332's check is met by refusal. -b name=value stays inside the encapsulated request; the help says so.
- -w reports size_download, size_header, size_upload and HTTP 1.1. Amended ADR-1157.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: b5ce1de2 06689101 56034a22 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52225098129 passed
