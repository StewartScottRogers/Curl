---
id: BL-7015
title: Fix fitness finding STD-542: RTSP reuses a connection after `Connection: close`, so the next URL fails (regression from ADR-1671)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyHeadParser.cs, Transfer/Networking/Curl.Networking.UnitLibrary/PoolingConnector.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7015 — Fix fitness finding STD-542: RTSP reuses a connection after `Connection: close`, so the next URL fails (regression from ADR-1671)

## Goal

Finding STD-542 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-542: RTSP reuses a connection after `Connection: close`, so the next URL fails (regression from ADR-1671)

- **Severity / confidence:** Medium, Confirmed. **Area:** RTSP connection reuse. **Platform:** Windows and Linux.
- **Set-up:** `python mock.py P rtsp`
- **Repro:** `curl -s -m 5 -w '[%{exitcode} %{num_connects}]' rtsp://127.0.0.1:P/a rtsp://127.0.0.1:P/b`
- **Expected:** `hello[0 1]hello[0 1]`. curl prints `shutting down connection #0` and opens a new connection.
- **Actual:** the first URL works. The second prints `Reusing existing rtsp: connection`, then fails with exit 56 (`Recv failure: Connection was aborted`) on Windows and 52 on Linux. If the server says `close` but stays open, the port still reuses the connection.
- **Source:** `Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspReplyHeadParser.cs` calls `session.CloseConnection()` only for an oversized Content-Length (about line 289); nothing I found handles `Connection: close`. ADR-1671 removed the dead-connection check in `PoolingConnector.cs`, which had hidden this.
- **Acceptance:** the repro prints `hello[0 1]hello[0 1]` on both platforms. A server that closes without the header still behaves as ADR-1671 measured.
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

- [x] STD-542's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (lane 4): fixed. Cause: `RtspReplyHeadParser` ignored `Connection:`; a value naming `close` among its comma-separated options now closes the connection after the transfer. `PoolingConnector` is unchanged, so a server that closes without the header behaves as ADR-1671 measured. No ADR: this is curl's behaviour as the finding measured it. Tests: `FitnessStd542Tests`. Rtsp tests 445 passed, 6 skipped; the whole fast run made by Measure-CodeQuality had no failure; Rtsp library inside the gates; format clean.
- Criterion 1: the repro prints `hello[0 1]hello[0 1]` on Windows with the built `curl.exe` (server closing and holding open). Not run on Linux, so left unticked; the fix and its tests are platform-neutral.
- Not measured here on curl 8.24.0 (no binary on this PC, Docker not running): how 8.24.0 splits the `Connection` value. The comma-separated reading matches what `HttpConnectionPersistence` does. curl 8.22.0 never reuses an RTSP connection, so it cannot settle it. Also not measured: a `401` carrying `Connection: close` that is then answered - Curl still sends the answer on the same connection (read from `RtspProtocolHandler.ExchangeAsync`).
- 2026-12-22 (coordinator): criterion 1 on Linux: 9c84c0c877 published for linux-x64 (self-contained, not native AOT) and run under WSL2 Ubuntu against a C# mock of the finding's server prints `hello[0 1]hello[0 1]`, both when the server closes and when it says `close` but holds the connection open.
- 2026-12-22: CI run 51176245761 (0606877673): Build and test passed on Windows and Linux, and Quality gates (windows-latest) passed. macOS had not run yet.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 125ac210 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. Not started: lanes were cut to four because the PC was freezing.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 125ac210 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. Fixed and pushed; CI run 51176245761 (0606877673) passed the build, fast tests and quality gates on Windows and the build and fast tests on Linux.
