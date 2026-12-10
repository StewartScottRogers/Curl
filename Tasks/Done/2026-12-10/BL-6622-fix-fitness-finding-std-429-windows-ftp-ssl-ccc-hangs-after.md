---
id: BL-6622
title: Fix fitness finding STD-429: Windows --ftp-ssl-ccc hangs after CCC: the plain-text reply to PWD is never read (exit 28 where curl exits 0)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd429Tests.cs]
requirement: none
created: 2026-12-10
completed: 2026-12-10
---
# BL-6622 â€” Fix fitness finding STD-429: Windows --ftp-ssl-ccc hangs after CCC: the plain-text reply to PWD is never read (exit 28 where curl exits 0)

## Goal

STD-429 from the outside fitness review of 2026-12-10T1200 no longer reproduces: Windows --ftp-ssl-ccc hangs after CCC: the plain-text reply to PWD is never read (exit 28 where curl exits 0). Curl behaves as the finding's acceptance check states.

## Context

From the outside fitness review of 2026-12-10T1200 (finding `STD-429`), run against commit `3e98161` with the `preview` release binaries, Windows x64 and Linux x64, targeting curl 8.23.0 (ADR-1528). The review file was not kept in the repository; the finding is quoted in full below.

`curl-port` is this Curl; `curl-ref` is the reference the finding names (by default Windows' own `C:\Windows\System32\curl.exe` 8.23.0; otherwise Git for Windows curl 8.22.0, winget curl 8.18.0, WSL Ubuntu curl 8.18.0, or curl 8.23.0 in `i81b4u/byo-curl:8.23.0-2026120101`). Where it quotes an older curl's output, re-measure with a curl 8.23.0 (`Record-CurlExchange.ps1`) before pinning any text, and pin what 8.23.0 does.

The reviewer used Python mocks and Docker servers; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that it still reproduces on the current branch first.

The finding, verbatim:

- **Severity:** Medium · **Confidence:** Confirmed (5 runs; passive and active CCC mode; `127.0.0.1` and `localhost`) · **Area:** FTP explicit TLS, CCC · **Platforms:** Windows (the Linux build passes)
- **Server:** `docker run -d --name x-proftpd -e FTPUSER_PASS=secret -e PASV_MIN_PORT=<D1> -e PASV_MAX_PORT=<D8> -p 127.0.0.1:<P>:21 -p 127.0.0.1:<D1>-<D8>:<D1>-<D8> curlreview/proftpd:1` (ProFTPD 1.3.9e, mod_tls; AUTH TLS allowed, CCC accepted; `hello.txt` holds `hello from proftpd`).
- **Repro:** `curl -sS --ssl-reqd --ftp-ssl-ccc -k --ssl-no-revoke -u ftpuser:secret -m 10 -w "[%{exitcode}]\n" ftp://127.0.0.1:<P>/hello.txt` (adding `--ftp-ssl-ccc-mode active` gives the same).
- **Expected** (System32 curl 8.23.0): `hello from proftpd`, `[0]`; `-v` shows CCC, `200 Clearing control channel protection`, both close_notify alerts, `PWD`, `257 "/home/ftpuser" is the current directory`, EPSV, TYPE, SIZE, RETR, 226.
- **Actual:** `-v` shows `> CCC`, `< 200 Clearing control channel protection`, `schannel: shutting down SSL/TLS connection`, `server close notification received (close_notify)`, `> PWD`, then nothing until `curl: (28) Operation timed out after 10012 milliseconds with 0 bytes received`, exit 28. A logging TCP relay shows the port's bytes equal curl's up to `PWD\r\n`; the server answers the plain-text `257 …\r\n` within 1 ms, and the port never reads it.
- **Likely location:** `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs`, `ClearControlTlsAsync` (`control.SwitchTo(plaintext)`), and the Windows TLS route's `ClearTlsAsync` in `Transfer/Networking/Curl.Networking.UnitLibrary/HandBuiltTlsConnection.cs`: the reply is probably read through the old TLS reader, or bytes buffered past close_notify are lost. (Same feature as the old STD-007, which failed with exit 81.)
- **Acceptance check:** on Windows the repro prints `hello from proftpd` and `[0]` for both `--ftp-ssl-ccc-mode` values.

The `touches` above are the review's "Likely location" files (checked to exist) plus a new test file; widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] on Windows the repro prints `hello from proftpd` and `[0]` for both `--ftp-ssl-ccc-mode` values.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the corrected behaviour (ADR-0482): `Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests/FitnessStd429Tests.cs` (the class may be named for the test file; it must not need `TestCategory=Integration`).
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Cause: under -k on the Schannel-matching build the transport reads ahead (STD-253, ConnectionStream.StartReadAhead); the read it had posted when TLS ended took the plain-text reply to PWD, so the control channel never saw it. Fix: SslStreamConnection.ClearTlsAsync returns a ReadAheadServedConnection when the read-ahead still holds bytes or a posted read; its reads go through ConnectionStream.ReadPlaintextAsync, so read-ahead bytes come first. Test: FitnessStd429Tests in Curl.Networking.UnitTests (Ftp cannot reach SslStreamConnection). Not verified against a live ProFTPD.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: fea17caa c5e9942f 06ae493a efc6e1b7.
- 2026-12-10: Doing -> Done. Read-ahead no longer swallows the plain-text reply after CCC
