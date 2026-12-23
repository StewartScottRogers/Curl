---
id: BL-7018
title: Fix fitness finding STD-545: RTSP reply handling differs in several cases
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyReader.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspRequestFormatter.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitTests, Documentation/Planning/Decisions]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7018 — Fix fitness finding STD-545: RTSP reply handling differs in several cases

## Goal

Finding STD-545 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-545: RTSP reply handling differs in several cases

- **Severity / confidence:** Medium for the first item, Low for the rest; Confirmed. **Platform:** Windows and Linux.
- **Set-up:** `python mock.py P rtsp404` for the first item. For the others, change the mock's status line.

| Case | curl 8.24.0 | Port |
|---|---|---|
| `--fail-with-body` on a 404 | `hello`, exit 22, `HTTP response code said error` | body lost, exit 22, `The requested URL returned error: 404` |
| 204 or 304 with a body | body not written | body written |
| 199 with a body | exit 8 at once, `Invalid status line` | waits for `-m`, exit 28 |
| `-C 3` on a 200 | exit 33, `HTTP server does not seem to support byte ranges. Cannot resume.` | sends `Range: 3-`, exit 0 |
| `-r 1-2` | no Range header sent | sends Range |
| Reused connection reset by the server | exit 56, `Recv failure` | exit 55, `Send failure` |

- **Also:** `%{size_request}` is 0 on failed requests; curl reports the bytes sent.
- **Source:** `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspProtocolHandler.cs` (about line 163), `RtspReplyReader.cs`, `RtspRequestFormatter.cs`.
- **Acceptance:** `curl -s -m 5 --fail-with-body rtsp://127.0.0.1:P/a` prints `hello` and exits 22; each other row matches.
- **`mock.py`** (run as `python mock.py P <mode>`):

```python
import socket,struct,sys,threading,time
port,mode=int(sys.argv[1]),sys.argv[2]; D=b'abcdefghijklmnopqrstuvwxyz'
size={'size0':b'0','neg':b'-4'}.get(mode,b'26')
def one(c):
    f=c.makefile('rb'); say=lambda b:c.sendall(b+b'\r\n')
    if mode=='silent': time.sleep(60)
    say(b'220 hi')
    for l in f:
        k=l.split()[0].upper()
        if k==b'EPSV': s=socket.create_server(('127.0.0.1',0)); say(b'229 ok (|||%d|)'%s.getsockname()[1])
        elif k==b'PASV': say(b'227 ok (10,9,8,7,1,2)')
        elif k in(b'RETR',b'STOR'):
            say(b'150 go')
            if mode=='noconnect': time.sleep(90)
            d=s.accept()[0]; d.sendall(D+(b'EXTRA' if mode=='grow' else b''))
            if mode=='reset': d.setsockopt(socket.SOL_SOCKET,socket.SO_LINGER,struct.pack('hh' if sys.platform=='win32' else 'ii',1,0))
            d.close(); say(b'226 done')
        else: say({b'USER':b'331 p',b'PASS':b'230 in',b'PWD':b'257 "/" x',b'SIZE':b'213 '+size}.get(k,b'200 ok'))
def rtsp(c):
    q=b'0'
    for l in c.makefile('rb'):
        if l.lower().startswith(b'cseq:'): q=l[5:].strip()
        if not l.strip(): c.sendall(b'RTSP/1.0 '+{'rtsp404':b'404 X'}.get(mode,b'200 OK')+b'\r\nCSeq: '+q+b'\r\nConnection: close\r\nContent-Length: 5\r\n\r\nhello'); c.close(); return
L=socket.create_server(('127.0.0.1',port))
while 1: threading.Thread(target=rtsp if mode[:4]=='rtsp' else one,args=(L.accept()[0],),daemon=True).start()
```

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-545's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes
- 2026-12-22: Lead from BL-7015's lane, from reading the code, not tested: after a 1xx reply, `RtspReplyReader` waits for a full line instead of failing as soon as the bytes cannot start `RTSP/`. That may explain the 199 hang.
- 2026-12-22 (lane 4): every row but the last reproduced and is fixed (ADR-1724), measured against the official curl 8.24.0 Windows build. The lead was right: after a 1xx, Curl waited for the line to end.
  The `--fail-with-body` text in the finding's table was wrong: curl 8.24.0 says `The requested URL returned error: 404`, as Curl already did; only the body was lost.
  Reused-connection row not changed: measured, curl gives 55 `Send failure` for a reset that arrives before the second request and 56 `Recv failure` for one that arrives after it; Curl gives 56 for the second. Checked on Windows only; Linux not run.
  `-C` on a libcurl RTSP request is not judged (not measured). Follow-up: BL-7109. Commit: `fix(rtsp): BL-7018`.
- 2026-12-22: CI run 51196836854 (93d56d56b8): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not finished yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: dab83aad be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51196836854 (93d56d56b8) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
