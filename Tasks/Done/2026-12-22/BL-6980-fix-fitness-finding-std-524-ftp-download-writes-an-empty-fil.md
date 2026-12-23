---
id: BL-6980
title: Fix fitness finding STD-524: FTP download writes an empty file with exit 0 when `SIZE` answers `213 0` but the file has data (8.23.0 and 8.24.0 agree)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-6980 — Fix fitness finding STD-524: FTP download writes an empty file with exit 0 when `SIZE` answers `213 0` but the file has data (8.23.0 and 8.24.0 agree)

## Goal

Finding STD-524 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-524: FTP download writes an empty file with exit 0 when `SIZE` answers `213 0` but the file has data (8.23.0 and 8.24.0 agree)

- **Severity / confidence:** High, Confirmed. **Area:** FTP and FTPS downloads. **Platform:** Windows and Linux.
- **Set-up:** `python mock.py P size0`. Also reproduced on Linux with a real server: pyftpdlib 2.2.0 with `use_sendfile=False` and root `/`, fetching `ftp://127.0.0.1:P/%2fproc/version`.
- **Repro:** `curl -sS -m 5 -w '[%{exitcode} %{size_download}]' ftp://127.0.0.1:P/f`
- **Expected:** `abcdefghijklmnopqrstuvwxyz[0 26]`. curl treats 0 as unknown; `-v` shows `Getting file with size: -1`.
- **Actual:** `[0 0]`, no error, `-v` shows `Getting file with size: 0`. With `-o`, a 0-byte file. From pyftpdlib curl gets 166 bytes and the port gets 0.
- **Limits:** vsftpd and ProFTPD send no data for such files, so they do not show the fault. The bytes do arrive if the 150 reply carries a byte count, or with `-C 3`.
- **Source:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `PositionAsync` (`expectedSize = LimitToWindow(fileSize)`, about line 2580) and the `expectedSize == 0 ? AwaitEmptyDownloadAsync()` branch (about line 2725).
- **Acceptance:** the repro prints `abcdefghijklmnopqrstuvwxyz[0 26]`. A truly empty file still gives exit 0 and a 0-byte output, and `-v` shows size `-1`.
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

- [x] STD-524's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured with `Record-CurlExchange.ps1 -Ftp` against curl 8.24.0 and 8.23.0: `213 0` gives `Getting file with size: -1`
and all 26 bytes; an empty file exits 0 with 0 bytes; `-C`, `-r` past 0 and `-I` take the 0 as the size (unchanged).
Curl.Console built here repeats the repro (`[0 26]`, size -1) on Windows. Linux was not run: the changed code has no
platform branch. `FtpFailedTransferTimingTests` pinned "a `SIZE` 0 file takes no data", which curl contradicts; its
reply now announces `(0 bytes)` on the 150, where 8.23.0 takes nothing, so its assertions stand.
`Measure-CodeQuality.ps1 -Library` reported 0 failing members; all 17 test projects it ran passed.

## Log

- 2026-12-21: Created.
- 2026-12-21: Backlog -> Doing. Criteria at claim: 90bd0f08 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. An FTP download whose SIZE is 0 now takes the data (95d66e516a). CI run 50987040405 (95d66e516a) passed build, tests (Windows, Linux, macOS) and quality.
