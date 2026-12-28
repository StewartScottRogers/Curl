---
id: BL-7492
title: Fix fitness finding EXT-339: --openapi lets one argument add headers and sends an empty required body
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OpenApi/Curl.Extension.OpenApi.UnitLibrary]
requirement: none
created: 2026-12-27
completed: 2026-12-28
---
# BL-7492 — Fix fitness finding EXT-339: --openapi lets one argument add headers and sends an empty required body

## Goal

EXT-339 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-339 [Low] (new): `--openapi` lets a header or cookie argument add more headers or cookies, and sends an empty request for a required body

- Confidence: Confirmed
- Protocol/area: --openapi
- Repro: description with `GET /pets/{id}` having a header parameter `X-H` and cookie parameters `c`, `d`, and `POST /pets` (operationId addPet) with `requestBody: {required: true, content: application/json object with properties}`.
  a. argument `X-H=v<CR><LF>Injected: 1` (bash: `$'X-H=v\r\nInjected: 1'`), b. `c='a; admin=1'`, c. `curl --openapi s.json --operation addPet`
- Expected: a, b: the value stays one field value (rejected or percent-encoded, as path and query values are, ADR-1083); c: exit 2 (required body missing).
- Actual: a. the server receives a separate `Injected: 1` header, exit 0. b. `Cookie: c=a; admin=1`. c. `POST /pets` with no body and no Content-Type, exit 0.
- Likely location: Extended/Features/OpenApi parameter serializer / request builder.
- Acceptance check: all three exit 2 or send one escaped value.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-339's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

- Lane 2: fixed in the OpenAPI extension; BL-7512's check covers WithRequestHeaders, not the -H arguments this expander writes, so the refusal is here. ADR-2011. ClaimedArguments gained OtherArguments (outside `touches`) so a required body given with -d, --json or -T still passes. The three repros run with a built curl on Windows: exit 2 each. Also: a blank header value is sent as `name;`, and allowReserved encodes # [ ] & = +.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: fbb32be3 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-28: Doing -> Done. CI run 52239115230 passed
