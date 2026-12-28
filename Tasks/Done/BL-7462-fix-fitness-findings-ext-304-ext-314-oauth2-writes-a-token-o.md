---
id: BL-7462
title: Fix fitness findings EXT-304, EXT-314: OAuth2 writes a token or device code with control characters raw
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs, Extended/Features/OAuth2/Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2DeviceAuthorizationFlow.cs]
requirement: none
created: 2026-12-27
completed: 2026-12-27
---
# BL-7462 — Fix fitness findings EXT-304, EXT-314: OAuth2 writes a token or device code with control characters raw

## Goal

EXT-304, EXT-314 from the outside fitness review of 2026-12-27T1135 no longer reproduce: Curl behaves as each acceptance check states.

## Context

From the outside fitness review of 2026-12-27T1135 (https://github.com/StewartScottRogers/Surly/blob/5925683054e5d7a06298bad8788d767ca3562360/DockerServerTests/reports/Curl-Fitness-Review-2026-12-27T1135.md), run against commit `0de3079344` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Stewart asked for its findings to be filed and worked, as Surly's message of 2026-12-27 says. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Schannel-only text was judged against Windows' own curl 8.23.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Conformance/Known-Upstream-Curl-Defects.md` instead (ADR-1611). EXT- findings are judged against their specification, not against curl.

Check first that it still reproduces on the current branch, which has fixes the reviewed build lacks. `P` and `U` stand for a free local port and a server's URL. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. Test only against servers on this computer.

The findings, verbatim:

### EXT-304 [High] (new): an OAuth2 `access_token` containing CR LF is written raw into the request, injecting headers or a whole second request

- Confidence: Confirmed (Windows; twice, plus replay from the token cache)
- Protocol/area: `--oauth2-client-credentials` (and the other flows that send the token)
- Repro: token server on 27310 (any logging HTTP server on 27301 as the resource):
  ```
  import json
  from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
  class H(BaseHTTPRequestHandler):
      protocol_version='HTTP/1.1'
      def do_POST(s):
          s.rfile.read(int(s.headers['content-length']))
          t='T\r\n\r\nDELETE /smuggled HTTP/1.1\r\nHost: x\r\nX-A: '
          o=json.dumps({"access_token":t,"token_type":"Bearer"}).encode(); s.send_response(200); s.send_header('Content-Type','application/json'); s.send_header('Content-Length',str(len(o))); s.end_headers(); s.wfile.write(o)
  ThreadingHTTPServer(('127.0.0.1',27310),H).serve_forever()
  ```
  `curl --oauth2-client-credentials http://127.0.0.1:27310/t --oauth2-client-id c --oauth2-client-secret s --oauth2-token-cache dir http://127.0.0.1:27301/a`
- Expected: the token is refused (RFC 6749 appendix A.12: access_token is VSCHAR only), exit 8 or 43, nothing sent to the resource.
- Actual: exit 0. The resource server receives `GET /a` ending at `Authorization: Bearer T`, then a second request `DELETE /smuggled HTTP/1.1` / `Host: x`. With `'T\r\nX-Injected: yes'` (or a bare LF) the resource receives an extra `X-Injected: yes` header, again on later runs from the cache. A NUL is silently dropped. Precondition: a hostile or compromised token endpoint.
- Likely location: `Curl.Extension.OAuth2.UnitLibrary/Options/OAuth2TransferHook.cs` `WithToken` / the token response parser (no character check).
- Acceptance check: the repro exits non-zero and the resource server logs no request.

### EXT-314 [Medium] (new): the OAuth2 device flow prints the server's `user_code` and `verification_uri` with raw terminal control characters

- Confidence: Confirmed (Windows, twice)
- Protocol/area: `--oauth2-device`
- Repro: a server on 27308 answering the device request with `{"device_code":"DC","user_code":"\u001b[31mRED\u001b]0;title\u0007","verification_uri":"http://x/\u001b[2J","verification_uri_complete":"http://x/\r\nfake: line","expires_in":6,"interval":1}` and the token request with 400 `{"error":"authorization_pending"}`:
  `curl --oauth2-device http://127.0.0.1:27308/token --oauth2-device-url http://127.0.0.1:27308/device --oauth2-client-id c http://127.0.0.1:27301/a`
- Expected: control characters escaped, as the port does for other server text (the token endpoint's `error_description` is printed `\x1B[31mbad\x0D\x0AX`; ADR-1861, ADR-1887).
- Actual: stderr holds the raw bytes ESC `[2J` (clear screen), ESC `]0;title` BEL (set window title), and a CR LF that starts a forged line `fake: line, which carries the code.`
- Likely location: `Curl.Extension.OAuth2.UnitLibrary/Flows/OAuth2DeviceAuthorizationFlow.cs` (instruction message not passed through `ServerTextEscaping`).
- Acceptance check: the same run shows `\x1B[2J` and no 0x1B byte on stderr.

The `touches` above are the review's likely source files, or the nearest match where it named none; widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] EXT-304's acceptance check holds on the platforms it names.
- [x] EXT-314's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]`.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and the fast tests pass.

## Notes

Commit `fix(oauth2): BL-7462`, ADR-1996. Both acceptance checks run on Windows against the built tool: EXT-304 exit 8 and no connection to the resource; EXT-314 no 0x1B byte on stderr. The code has no platform-specific path, and the unit tests run on Windows and Linux.

## Log

- 2026-12-27: Created.
- 2026-12-27: Backlog -> Doing. Criteria at claim: 9b1ca12d 7de101dd 1f86c427 722cb6df c271975f 5b435bc9.
- 2026-12-27: Doing -> Done. CI run 52198060877 passed
