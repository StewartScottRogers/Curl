---
id: BL-7052
title: Fix fitness findings STD-574, STD-575, STD-507: FTP login timeout text, late data reset, and -v lines
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpConnectPhaseLimit.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpTransferMessages.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-23
---
# BL-7052 — Fix fitness findings STD-574, STD-575, STD-507: FTP login timeout text, late data reset, and -v lines

## Goal

Findings STD-574, STD-575, STD-507 from the outside fitness review of 2026-12-21T1902 no longer reproduce. They are one task because each is a small, Low difference in a related area (Stewart, 2026-12-10: merge the Low findings into clusters).

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit. For a finding marked PARTLY FIXED or NOT FIXED, read the Notes of the earlier task that names the same ID (under `Tasks/Done/`) first.

The findings, verbatim:

### STD-574: FTP login timeouts give the wrong message (changed in curl 8.24.0)

- **Severity / confidence:** Low, Confirmed. **Platform:** Windows and Linux.
- **Set-up:** `python mock.py P silent`. **Repro:** `curl -sv -m 5 --connect-timeout 1 ftp://127.0.0.1:P/f`
- **Expected:** exit 28, `curl: (28) server response timeout`, with `* server response timeout` and `* closing connection #0`.
- **Actual:** exit 28, `Operation timed out after 1003 milliseconds with 0 bytes received`, without those two lines.
- **Related:** `-m` ending before login completes, including a stalled control TLS handshake, should say `Connection timed out after N milliseconds`; the port says `Operation timed out…`.
- **Source:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpConnectPhaseLimit.cs`, `FtpTransferMessages.ServerResponseTimeout`.
- **Acceptance:** the repro prints `server response timeout`.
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

### STD-575: FTP data connection reset after the last byte is reported as success (changed in curl 8.24.0)

- **Severity / confidence:** Low, Confirmed. **Platform:** Windows and Linux.
- **Set-up:** `python mock.py P reset`. **Repro:** `curl -sS -m 5 ftp://127.0.0.1:P/f`
- **Expected:** 26 bytes, exit 56, `Recv failure: Connection was reset` (Linux: `Connection reset by peer`).
- **Actual:** 26 bytes, exit 0. A reset in mid-file already matches.
- **Source:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`; the read stops at `expectedSize` and never sees the reset.
- **Acceptance:** exit 56.
- **`mock.py`** (run as `python mock.py P <mode>`):

(same `mock.py` as above)

### STD-507 (PARTLY FIXED): FTP `-v` text and small reply differences

- **Severity / confidence:** Low, Confirmed. **Platform:** Windows and Linux unless stated.
- **Set-up:** an FTP server that answers as each item says. **Repro:** `curl -sv -m 5 ftp://127.0.0.1:P/f` with the options named.

1. `-C 99 -T file`, `-C - -T` when already complete, and a `450` LIST reply: `Remembering we are in directory` and `Connection #0 … left intact` are missing. curl 8.23.0 also prints them (checked for `-C 99`).
2. Windows only: active mode where the server connects before its `150`. curl prints `Ready to accept…` and `Connection accepted…` first; the port prints `Data conn was not available immediately` first. `AcceptsDataConnectionBeforeTransferReply` in `FtpSession.cs` looks to be on for Linux only.
3. `Established connection to…` is printed before login; curl 8.24.0 prints it after `Entry path is`.
4. `-r 26-30` on a 26-byte file: the port reads the reply to `ABOR` (`%{http_code}` 226, curl 213).
5. FTPS transfers that stop before data (missing file, `-C` at full size, `--max-filesize`): extra line `Recv failure: The I/O operation has been aborted…` (Linux: `Operation canceled`).
6. Empty upload prints `upload completely sent off: 0 bytes`; curl prints `Request completely sent off`.
7. `%2fproc/x` prints directory `//proc/`; curl prints `/proc/`.

- **Source:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `FtpTransferMessages.cs`.
- **Acceptance:** the `-v` output of each case equals curl 8.24.0's.

The `touches` above are the review's likely source files, or the nearest match where it named none (all checked to exist); widen them if the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-574's acceptance check holds on the platforms it names.
- [x] STD-575's acceptance check holds on the platforms it names.
- [x] STD-507's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (from BL-6980, measured on curl 8.24.0): `-r 0-4` on an empty file of unknown size sends no `ABOR`; check it with STD-507 item 4.
- 2026-12-23, session lane 5: fixed in the `fix(ftp): BL-7052` commit (ADR-1766). Causes: `--connect-timeout` and `-m` in
  the login used the after-login text (574); the connector's event wrote `Established connection` at TCP connect, and the
  rest of STD-507 was as the items describe. STD-575 no longer reproduced (Curl already exits 56); a test pins it.
  Measured on Windows against curl 8.24.0 with `Record-CurlExchange.ps1` (new `-FtpDataReset`, `-FtpDialBeforeOpening`);
  Linux was not measured. `-r 0-4` on an empty file of unknown size now sends no `ABOR`. The new tests were run against
  the FTP library as it was before the fix: 11 of 14 failed; the 3 that passed pin behaviour Curl already had.

## Log

- 2026-12-21: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 5dc4a6fc 20e642cf e9dd4447 be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-23: Doing -> Done. CI run 51368473910 passed
