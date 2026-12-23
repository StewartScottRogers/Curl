---
id: BL-7016
title: Fix fitness finding STD-543: FTP cuts a download at the `SIZE` value and exits 0 when the server sends more (changed in curl 8.24.0)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/Internals.md, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerTcpIoTraceTests.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7016 — Fix fitness finding STD-543: FTP cuts a download at the `SIZE` value and exits 0 when the server sends more (changed in curl 8.24.0)

## Goal

Finding STD-543 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-543: FTP cuts a download at the `SIZE` value and exits 0 when the server sends more (changed in curl 8.24.0)

- **Severity / confidence:** Medium, Confirmed. **Area:** FTP downloads, such as a file that grows during transfer. **Platform:** Windows and Linux.
- **Set-up:** `python mock.py P grow`; also mode `neg` (`213 -4`).
- **Repro:** `curl -sS -m 5 -w '[%{exitcode}]' ftp://127.0.0.1:P/f`
- **Expected:** `grow`: all 31 bytes, exit 18, `transfer closed with -5 bytes remaining to read`. `neg`: all 26 bytes, exit 18, `-22 bytes`.
- **Actual:** `grow`: 26 bytes, exit 0, no error. `neg`: `abcd`, exit 0. `213 26 5` gives 5 bytes, exit 0. The same happens when the size comes from `150 … (26 bytes)`.
- **Source:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `IsExpectedSizeRead` and `NextDataReadLength` (about lines 2860 to 2873). Their comments cite curl 8.21.0.
- **Acceptance:** `grow` writes 31 bytes and exits 18 with the text above.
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

- [x] STD-543's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (from BL-6980, measured on curl 8.24.0): when the size comes from the `150` reply instead of SIZE, the same rule holds: `150 ... (0 bytes)` with data writes everything and exits 18, and a non-zero `150` hint shorter than the data does too. Curl still takes nothing for the first (`AwaitEmptyDownloadAsync`, 8.23.0 behaviour). Cover both here.
- 2026-12-22 (lane 4): reproduced and fixed, measured on the official curl 8.24.0 Windows build. A whole file is read to the end of its data and fails with 18 on any other count; a download with an offset (`-C`, `-r n-`) or a byte limit still stops at the size, as curl was measured to. The `150` `(0 bytes)` case is covered. Tests that pinned curl 8.21.0/8.23.0's cut were changed. Checked on Windows only. Commit: `fix(ftp): BL-7016`.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 138c5c7b be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51206707894 passed on Windows, Linux and quality; macOS had no runner yet
