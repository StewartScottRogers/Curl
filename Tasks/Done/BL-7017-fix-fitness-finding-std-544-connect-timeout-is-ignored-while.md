---
id: BL-7017
title: Fix fitness finding STD-544: `--connect-timeout` is ignored while an FTP data connection is being made (changed in curl 8.24.0)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp, Hosts/Curl/Curl.Console.UnitTests/CurlCommandRunnerFtpTimeLimitTests.cs, Hosts/Curl/Curl.Console.UnitTests/CurlCompositionTests.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Ftp.cs, Transfer/Networking/Curl.Networking.UnitLibrary/TcpConnector.ConnectEntry.cs]
requirement: none
created: 2026-12-21
completed: 2026-12-22
---
# BL-7017 — Fix fitness finding STD-544: `--connect-timeout` is ignored while an FTP data connection is being made (changed in curl 8.24.0)

## Goal

Finding STD-544 from the outside fitness review of 2026-12-21T1902 no longer reproduces: Curl behaves as its acceptance check states.

## Context

From the outside fitness review of 2026-12-21T1902, run against commit `f741b75131` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. No Schannel build of 8.24.0 exists, so Schannel-only text was judged against Windows' own curl 8.23.0 and Git for Windows curl 8.22.0. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

Check first that it still reproduces on the current branch. `P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The finding, verbatim:

### STD-544: `--connect-timeout` is ignored while an FTP data connection is being made (changed in curl 8.24.0)

- **Severity / confidence:** Medium, Confirmed. **Area:** FTP active and passive. **Platform:** Windows and Linux.
- **Set-up and repro:**
  1. `python mock.py P noconnect`; `curl -sS -m 5 -P 127.0.0.1 --connect-timeout 1 ftp://127.0.0.1:P/f`
  2. `python mock.py P pasv`; `curl -sS -m 5 --connect-timeout 1 --disable-epsv --no-ftp-skip-pasv-ip ftp://127.0.0.1:P/f`
- **Expected:** (1) exit 12, `Accept timeout occurred while waiting server connect`, about 1 s after the wait begins. (2) exit 28, `Connection timeout after N ms`, in 1 to 2 s.
- **Actual:** both run until `-m`: exit 28, `Operation timed out after 50xx milliseconds…`. Without `-m`, (1) waits 60 s and (2) waits for the OS timeout, 21 s on Windows. Active uploads and lists behave the same.
- **Source:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs` lines about 2082 and 3600 use only `context.FtpAcceptTimeout`. `FtpDataConnectLimit.cs` holds the right limit, but it appears to be applied only to the TLS handshake (about line 2235).
- **Acceptance:** (1) exits 12 and (2) exits 28 with the texts above, in under 3 s.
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

- [x] STD-544's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

- 2026-12-22 (lane 4, stopped for a PC reboot): work is on branch `factory/wip-BL-7017` (commit 4eb31154e6), not on `work/dark-factory`. Done: active accept wait is the shorter of the accept timeout and `--connect-timeout`, counted from the answered `EPRT`/`PORT`; passive data dial held to `--connect-timeout` (exit 28, curl 8.24.0 lines); partial-file `-v` line on exit 12; new `FitnessStd544Tests.cs`. Checks: the port binary matched curl 8.24.0 on exit code and message in loopback runs before the partial-file line and the tests were added; the three active and cancellation tests passed. Not passing: `ExecuteAsync_PassiveDataConnectionNeverOpens_...` hung the test run. Not run: full Ftp unit tests, Conformance and Console tests, quality gates, format. Next: find why that test hangs, then run the checks. Seen and not fixed (measured): when `--connect-timeout` ends the accept with `RETR` unanswered, curl also writes `Accept timeout occurred...`, `Remembering we are in directory ""`, `shutting down connection #0` and reports `%{response_code}` 000; the port does not.
- 2026-12-22 (lane 4, second claim): done, commit `fix(ftp): BL-7017`, ADR-1738 (supersedes ADR-0286's unlimited dial). Cause: passive dials and the active accept ignored `--connect-timeout`. The hang was in the tests, not the product: `ImmediateTimerTimeProvider` and `OneDueTimeTimeProvider` used the real timestamp, so the accept wait (now counted from the answered `EPRT`) was a few ticks short of the due time they fire on; both now stand still. Also fixed: an `OperationCanceledException` that is not the timer's is no longer called a connect timeout, and the unanswered-`RETR` lines and `%{response_code}` 000 (measured with curl 8.24.0, with and without `--connect-timeout`). CGR-101's test (curl 8.21.0 behaviour) removed. Criterion 1: proven on Windows against the built binary (1.8 s exit 28, 2.0 s exit 12, curl 8.24.0's lines); Linux not run, so left unticked for CI.
- 2026-12-22 (lane 4, Linux check): holds. `Curl.Console` at 07697b0838, published self-contained for linux-x64 without native AOT, run in WSL Ubuntu against a C# loopback stand-in in the same distribution: `-sS -m 5 -P 127.0.0.1 --connect-timeout 1` exit 12 in 2016 ms, `curl: (12) Accept timeout occurred while waiting server connect`; `-sS -m 5 --connect-timeout 1 --disable-epsv --no-ftp-skip-pasv-ip` exit 28 in 1834 ms, `curl: (28) Connection timeout after 1131 ms`. The native AOT binary was not run on Linux.

## Log

- 2026-12-21: Created.
- 2026-12-22: Backlog -> Doing. Criteria at claim: 25002ffc be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Backlog. PC reboot
- 2026-12-22: Backlog -> Doing. Criteria at claim: 25002ffc be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-22: Doing -> Done. CI run 51243180663 passed on Windows, Linux and quality; macOS tests are skipped
