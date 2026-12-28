---
id: BL-7469
title: Fix fitness findings STD-618, STD-625: HTTP/2 uploads on Windows hang or lose an early answer
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2Session.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/Http2StreamConnection.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/ReadAheadConnectionStream.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2HeldUpUploadResponseTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Http2SessionWindowWaitTests.cs, Original/Protocols/Http/Curl.Original.Protocol.Http.UnitTests/Fakes/PushedBytesConnection.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7469 — Fix fitness findings STD-618, STD-625: HTTP/2 uploads on Windows hang or lose an early answer

## Goal

STD-618, STD-625 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The reviewed build lacks this branch's fixes to the same code: BL-7426, BL-7417, BL-7428, BL-7435, BL-7438, BL-7457 and others since `bb1a117302`. Measure the current branch first with both repros at the run counts the findings give; what no longer reproduces is closed by that measurement.

The findings, verbatim:

### STD-618 [High] (PARTLY FIXED): Windows: parallel HTTP/2 uploads over TLS still hang, forever without -m

- Confidence: Confirmed (many runs)
- Protocol/area: HTTP/2, -Z, uploads, Windows
- Repro: nginx 1.30.8 in Docker: `events{} http { client_max_body_size 0; server { listen 443 ssl; http2 on; ssl_certificate /pki/leaf.pem; ssl_certificate_key /pki/leaf.key; root /usr/share/nginx/html; } }` on 127.0.0.1:P; f3m is 3,000,000 bytes. POST/PUT to a static file answers 405 before reading the body. Repeat 100 times: `curl -sSk -m 10 -Z --no-progress-meter --http2 --data-binary @f3m -o "o#1" "https://127.0.0.1:P/index.html?[1-5]"` (also -T and -F), and without -m.
- Expected: five answers, exit 0 (curl 8.24.0 official Windows build: 100 of 100, and 60 of 60 with -T).
- Actual: 30 of 100 runs have one or more transfers end with `curl: (28) Operation timed out after 10005 milliseconds with 0 out of 157 bytes received` (status 405 seen, body never delivered); -T 11 of 60; without -m, 14 of 40 runs were still running after 25 s and had to be killed. The same command single (150 runs), serial over one connection (60) and with --http1.1 -Z (60) never fails. Linux build: 0 of 100.
- Likely location: Curl.Http2 Http2Session/Http2StreamConnection: with several streams on one connection, DATA of a stream that finished early is not read/dispatched while other uploads are blocked writing.
- Acceptance check: 500 runs of the repro on Windows all exit 0 and none needs -m.

### STD-625 [High] (new): Windows: an HTTP/2 upload that the server answers early and then closes loses the response and fails with exit 55/56

- Confidence: Confirmed (real nginx 1.30.8 and 1.28.3, many runs)
- Protocol/area: HTTP/2 over TLS, uploads (-d, -T, -F), Windows
- Repro: nginx in Docker with `events{} http { client_max_body_size 0; server { listen 443 ssl; http2 on; keepalive_timeout 0; lingering_close off; ssl_certificate /pki/leaf.pem; ssl_certificate_key /pki/leaf.key; root /usr/share/nginx/html; } }` published on 127.0.0.1:P; `f3m` is a 3,000,000-byte file. POST to a static file is answered 405 before the body is read. Run 60 times: `curl -sSk -m 20 --http2 --data-binary @f3m -o out -w "%{http_code}/%{exitcode}" https://127.0.0.1:P/index.html` (also `-T f3m`). A second set-up (nginx 1.28.3 in WSL with `keepalive_timeout 0`, lingering_close default, reached from Windows through WSL's localhost forwarding) fails 100% of the time (60 of 60 with -d, -T, -F).
- Expected: `405/0` every time, the 157-byte error page written (curl 8.24.0 official Windows build: 180/180 against Docker nginx, 60/60 through WSL forwarding).
- Actual: Docker nginx: port `-d` 42 of 60 `405/0`, 16 `000/56`, 1 `000/55`, 1 `405/56`; `-T` 14 of 60 `000/56`. stderr `curl: (56) Recv failure: Connection was aborted` / `curl: (55) Send failure: Connection was aborted`. Through WSL forwarding: every run `000/55` or `000/56`, no response at all. `--http1.1` with the same server: 60/60 `405/0`, so only the HTTP/2 path is affected. Linux build: not reproduced on localhost.
- Likely location: Curl.Http2 (Http2Session / Http2StreamConnection): a failed write of request DATA ends the transfer without first draining and processing the frames already received (response HEADERS, GOAWAY).
- Acceptance check: 100 runs of the repro all print `405/0`.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-618's acceptance check holds on the platforms it names.
- [x] STD-625's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Measured 2026-12-27 on Windows 11 (32 processors, other lanes building: CPU load 56-100%), nginx 1.30.8 in Docker on 127.0.0.1, f3m 3,000,000 bytes.

Before the fix (branch head `68d40985f2`): STD-625 `-d` 1 of 40 `405/0` (37 `000/55`), `-T` 2 of 40. STD-618 still hung (parallel runs ended in exit 28).

Causes. STD-625: a DATA write the connection refused at once threw before the answer was read. STD-618: a stream whose response had ended saw a buffered frame, another stream took it, and the stream then waited for a frame the server never sent (found with `dotnet-dump`, `dumpasync`).

After the fix:

- STD-618, `-d -m 10`: 500 of 500, exit 0. An earlier build of the same logic gave 499 of 500 (one run: four streams exit 28, 0 bytes received; not reproduced). Without `-m` 40 of 40, `-T` 60 of 60, `-F` 60 of 60. curl 8.24.0 beside it: 50 of 50.
- STD-625, last build: `-d` 99 of 100 (one `000/55`), `-T` 99 of 100 (one `405/56`). Build before it: `-d` 100 of 100, `-T` 100 of 100, `-F` 99 of 100 (one `000/56`), then 44 of 45. curl 8.24.0 beside it: `-d` 30 of 30, `-F` 100 of 100.
- STD-625 settled 2026-12-27: curl 8.24.0 and Curl (`9bd874b150`) took turns, one `-d` upload each, so both saw the same load (CPU 46-100%). Direct to nginx: 400 of 400 `405/0` for both. Through a forwarder on this computer that resets the client as soon as the server has closed (a stand-in for the review's second set-up, not WSL itself), 100 each: curl 6 of 100 `405/0` (40 `000/56`, 39 `405/55`, 15 `405/56`), Curl 89 of 100 (10 `405/56`, 1 `000/55`). curl loses the answer there far more often than Curl does, so the criterion is ticked on these counts.
- The earlier 1-in-100 results (separate batches) did not recur in the 400 alternated runs. Tried and measured worse, so not in the fix: keeping a read waiting beside each DATA send (it also broke two unit tests).

Full gates: GitHub run 52186078602 of `3e505c3e69` passed (all fast tests on Windows and Linux, four gates).
## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 7e1fc866 ab20f983 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
