---
id: BL-6450
title: Fix fitness finding STD-316: `--ftp-ssl-control --ssl` warns that `--ssl` overrides `--ftp-ssl-control`, then still requires TLS and fails with exit 64
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptions.cs, CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd316Tests.cs]
requirement: none
created: 2026-12-05
completed: 2026-12-05
---
# BL-6450 — Fix fitness finding STD-316: `--ftp-ssl-control --ssl` warns that `--ssl` overrides `--ftp-ssl-control`, then still requires TLS and fails with exit 64

## Goal

STD-316 from the outside fitness review of 2026-12-05T1410 no longer reproduces: `--ftp-ssl-control --ssl` warns that `--ssl` overrides `--ftp-ssl-control`, then still requires TLS and fails with exit 64. Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-05T1410 (finding `STD-316`), run against commit `5742d1e64c` (v0.4.0-preview.10) with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Low · **Confidence:** Confirmed (Windows 2 runs, Linux 1) · **Area:** FTP command-line TLS level, both builds. The port is stricter than curl here (no credential or security weakening), but a script that works with curl fails.
- **Mock (`127.0.0.1:24031`, plain FTP that refuses TLS):**
  ```python
  import socket
  s=socket.socket(); s.bind(('127.0.0.1',24031)); s.listen(5)
  while True:
      c,_=s.accept(); f=c.makefile('rb'); w=lambda x:c.sendall((x+'\r\n').encode()); w('220 mock'); p=None
      for l in f:
          cmd=l.decode().split()[0].upper()
          if cmd=='AUTH': w('530 no tls')
          elif cmd=='USER': w('331 pw')
          elif cmd=='PASS': w('230 ok')
          elif cmd=='PWD': w('257 "/"')
          elif cmd=='TYPE': w('200 ok')
          elif cmd=='SIZE': w('213 16')
          elif cmd=='EPSV': p=socket.socket(); p.bind(('127.0.0.1',0)); p.listen(1); w('229 (|||%d|)'%p.getsockname()[1])
          elif cmd=='RETR': w('150 ok'); d,_=p.accept(); d.sendall(b'hello from mock\n'); d.close(); w('226 done')
          elif cmd=='QUIT': w('221 bye'); break
          else: w('500 ?')
      c.close()
  ```
- **Repro:** `curl-port -u a:b -m 10 --ftp-ssl-control --ssl ftp://127.0.0.1:24031/hello.txt -o out.txt; echo rc=$?`
- **Expected (System32 curl 8.23.0; WSL curl 8.18 the same):** the warnings `Warning: --ssl is an insecure option, consider --ssl-reqd instead` and `Warning: --ssl overrides --ftp-ssl-control`; `AUTH SSL` and `AUTH TLS` are refused and the login continues in plain text; `out.txt` holds `hello from mock`, rc=0. The last option wins: `--ssl --ftp-ssl-control` fails with `(64) Requested SSL level failed`.
- **Actual (Windows and Linux):** the same two warnings, then `curl: (64) Requested SSL level failed`, rc=64; the server sees only `AUTH SSL` and `AUTH TLS`.
- **Likely location:** `CommandLine/Cli/Curl.Cli.UnitLibrary/CommandLineOptions.cs`: the `--ssl` setter (about line 2170) warns but does not clear `FtpSslControlOnly`; `SetFtpSslControl` (about line 2188) clears neither; the effective level (about line 1139, `SslRequired || FtpSslControlOnly ? Required`) and `LibcurlSourceCode.ProtocolOptions.cs` (about line 114) rank control above try. `--ssl`/`--ftp-ssl` should clear `FtpSslControlOnly` and `--ftp-ssl-control` should clear `SslTry`; `--ssl-reqd` stays sticky.
- **Acceptance check:** the repro gives rc=0 and `out.txt` = `hello from mock`; `--ssl --ftp-ssl-control`, `--ssl-reqd --ssl` and `--ssl --ssl-reqd` against the same mock each still give `curl: (64) Requested SSL level failed` and send no `PASS`.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.
## Acceptance criteria

- [x] the repro gives rc=0 and `out.txt` = `hello from mock`; `--ssl --ftp-ssl-control`, `--ssl-reqd --ssl` and `--ssl --ssl-reqd` against the same mock each still give `curl: (64) Requested SSL level failed` and send no `PASS`.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `CommandLine/Cli/Curl.Cli.UnitTests/FitnessStd316Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.
## Notes

Cause: `SetSslTry` and `SetFtpSslControl` warned that one option overrides the other but cleared neither, and the effective level ranks control above try. Fix: `--ssl`/`--ftp-ssl` now clears `FtpSslControlOnly` and `--ftp-ssl-control` clears `SslTry`; `--ssl-reqd` is untouched and stays sticky. The `--libcurl` generator (`LibcurlSourceCode.ProtocolOptions.cs`) needed no change: it reads the same two flags, so it now agrees.

Measured: System32 curl 8.23.0 against a PowerShell loopback FTP mock (AUTH refused with 530, file over EPSV). `--ftp-ssl-control --ssl` and `--ftp-ssl-control --no-ssl --ssl` exit 0 with the file, `--libcurl` CURLUSESSL_TRY; `--ssl --ftp-ssl-control` exits 64 (CONTROL); `--ssl-reqd --ssl`, `--ssl --ssl-reqd`, `--ssl-reqd --ftp-ssl-control`, `--ftp-ssl-control --ssl-reqd` exit 64 (ALL); `--ssl --no-ftp-ssl-control` still tries. Curl built from this change gives the same rc and the same mock log for the four commands in the acceptance criterion. `--ai-help` unchanged: it states nothing about the interplay.

Not verified: Linux and macOS (no reference curl here); the finding says WSL curl 8.18 agrees.
## Log

- 2026-12-05: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: 33bd7397 6ae12d29 06ae493a efc6e1b7.
- 2026-12-05: Doing -> Done. Last of --ssl/--ftp-ssl and --ftp-ssl-control wins as in curl 8.23.0; --ssl-reqd sticky
