---
id: BL-6914
title: Fix fitness findings: file upload exit code, TELNET timeout text and request size, and SSH -v start-up lines differ from curl 8.24.0 (STD-504, 505, 506, 511)
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs, Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs, Wire/Ssh/Curl.Ssh.UnitLibrary/Negotiation/SshAlgorithmPreferences.cs, Original/Protocols/Ssh/Curl.Original.Protocol.Ssh.UnitLibrary/SshKeptSession.cs]
requirement: none
created: 2026-12-18
completed: 2026-12-19
---
# BL-6914 - Fix fitness findings: file upload exit code, TELNET timeout text and request size, and SSH -v start-up lines differ from curl 8.24.0 (STD-504, 505, 506, 511)

## Goal

Findings STD-504, STD-505, STD-506, STD-511 from the outside fitness review of 2026-12-18T1524 no longer reproduce. They are grouped into one task because each is a small, Low difference in the same area (Stewart, 2026-12-10: merge the Low findings into clusters). Curl behaves as each finding's acceptance check states; a finding found to be a plain curl defect goes to `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

## Context

From the outside fitness review of 2026-12-18T1524, run against commit `ba57f4cce5` (the `preview` release binaries, Windows x64 and Linux x64), targeting curl 8.24.0 (ADR-1641). Primary reference on Windows: official curl 8.24.0 for Windows (`curl-8.24.0_1-win64-mingw`, LibreSSL, no Schannel build); Schannel-only text is checked against System32 `curl.exe` 8.23.0. Linux: curl 8.24.0 in `i81b4u/byo-curl:8.24.0-2026121601` and `curlimages/curl:8.24.0`. Part B (EXT-) findings are tested against their specification, not against curl.

Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. The reviewer used Python mocks and real servers in Docker; rebuild any mock you need in PowerShell or C# (never Python). Mock servers bind 127.0.0.1 and port numbers are examples. Check that each finding still reproduces on the current branch first.

The findings, verbatim:

### STD-504: Linux file:// upload whose write fails returns exit 23 "Failure writing output to destination" instead of 55

- **Severity:** Low · **Confidence:** Confirmed · **Area:** file:// upload · **Platform:** Linux (Windows not tested: it has no `/dev/full`)
- **Repro:** `t.txt` is 18 bytes. `curl -sS -T t.txt file:///dev/full -w "[%{exitcode},%{size_upload}]\n"`
- **Expected (byo-curl 8.24.0, curlimages 8.24.0; WSL 8.18 the same):** `curl: (55) Failed sending data to the peer`, `[55,0]`.
- **Actual:** `curl: (23) Failure writing output to destination`, `[23,18]`. A 100000-byte upload gives the expected `[55,0]`: only an upload small enough to stay in the buffer goes wrong, because the error appears when the file is closed.
- **Likely location:** `Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileProtocolHandler.cs`, around line 1040 (`closeFailure` becomes `WriteError` with `FileTransferMessages.UploadCloseFailed`). The destination stream is buffered; curl writes each chunk at once, so a failing write is exit 55 with `size_upload` 0.
- **Acceptance check:** the repro prints `curl: (55) Failed sending data to the peer` and `[55,0]`.

### STD-505: TELNET `-m` with a non-empty `-T` file says "Time-out"; curl 8.24.0 says "Timeout was reached"

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TELNET · **Platform:** Windows, Linux
- **Server:** a Python mock that sends `hello\r\n` and then reads forever without closing. `tel.txt` holds `ping\nexit\n`.
- **Repro:** `curl -sS -m 2 -T tel.txt telnet://127.0.0.1:P`, and the same with `-v`.
- **Expected (official curl 8.24.0 Windows, byo-curl and curlimages 8.24.0):** `curl: (28) Timeout was reached`; `-v` ends with `* operation aborted by callback`, `* Time-out`, `* shutting down connection #0`. With an empty `-T` file curl 8.24.0 says `Time-out`. System32 8.23.0 says `Time-out` in every case, so this is an 8.24.0 change.
- **Actual:** `curl: (28) Time-out`, with no `operation aborted by callback` line. Standard input and the empty file already match.
- **Likely location:** `Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/TelnetProtocolHandler.cs`, `TimedOutResult`: the branch for `upload.IsSizeKnownAndFullyRead` keeps `Time-out`; under 8.24.0 that text applies only to an empty upload or none.
- **Acceptance check:** the repro prints `curl: (28) Timeout was reached` and its `-v` contains `* operation aborted by callback`; with an empty file it still prints `Time-out`.

### STD-506: TELNET `%{size_request}` leaves out the option-negotiation bytes curl sends (the rest of STD-465)

- **Severity:** Low · **Confidence:** Confirmed · **Area:** TELNET write-out · **Platform:** Windows, Linux
- **Server:** (1) a mock that sends `\xff\xfd\x18\xff\xfb\x01\xff\xfd\x1fhi\xff\xffthere\r\n`, reads until 2 s of silence, then closes; (2) `curlreview/telnetd:1` (`telnetd -F -p 23 -l /bin/sh`) with the input `cat /home/test/hello.txt\nexit\n` (30 bytes).
- **Repro:** `curl -sS -m 5 -T tel.txt -w "[%{exitcode} %{size_download} %{size_upload} %{size_request}]" telnet://127.0.0.1:P`, with `tel.txt` = `ping\nexit\n` (10 bytes) for the mock.
- **Expected (official curl 8.24.0 Windows, byo-curl 8.24.0):** the mock's line ends `40]`; telnetd gives `[0 146 30 60]`. Curl counts the negotiation replies it sends.
- **Actual:** the mock's line ends `10]`; telnetd gives `[0 146 30 30]`. A server that does no negotiation already matches.
- **Likely location:** `TelnetProtocolHandler.cs` (`Original/Protocols/Telnet/Curl.Original.Protocol.Telnet.UnitLibrary/`), where the transfer report is built: the request size counts only upload bytes; add the IAC negotiation bytes written to the socket.
- **Acceptance check:** the mock repro ends `40]` and the telnetd repro prints `[0 146 30 60]`, on both platforms.

### STD-511: SSH `-v` start-up lines differ from curl 8.24.0

- **Severity:** Low · **Confidence:** Confirmed · **Area:** SFTP/SCP `-v` · **Platform:** Windows, Linux
- **Server:** `linuxserver/openssh-server:10.3_p1-r2-ls244` (user `test`/`test`), run from a folder with no `id_rsa`.
- **Repro:** `curl -sv -k -u test:test sftp://<host>:P/config/az.txt -o out.txt`
- **Expected:** official curl 8.24.0 Windows: `* SSH: private key file ''`, `* SSH: libssh2 cryptography backend: openssl compatible`, `* SSH: no knownhosts file configured`, …, `* SSH: publickey authentication denied: Unable to extract public key from private key file: Unable to open private key file`. curlimages 8.24.0 (Linux): the same first two lines. Curl 8.24.0 prints no `* SSH: user '…'` line; with `--key k` the first line is `* SSH: private key file 'k'`.
- **Actual:** Windows: `* SSH: libssh2 cryptography backend: WinCNG`, then `* SSH: user 'test'`, and `publickey authentication denied: Reason unknown (-1)`. Linux: `* SSH: user 'test'` and no backend line.
- **Likely location:** the SSH session's verbose start-up reporting in `Original/Protocols/Ssh` and `Wire/Ssh` (the `CryptographyBackend` property in `Wire/Ssh/Curl.Ssh.UnitLibrary/Negotiation/SshAlgorithmPreferences.cs`, ADR-0262).
- **Acceptance check:** the first three `* SSH:` lines and the publickey-denied line equal curl 8.24.0's on each platform.

The `touches` above are the review's "Likely location" files (checked to exist); add the new test files and widen them as the lane rules allow when the real cause sits elsewhere.

## Acceptance criteria

- [x] STD-504's acceptance check holds on the platforms it names.
- [x] STD-505's acceptance check holds on the platforms it names.
- [x] STD-506's acceptance check holds on the platforms it names.
- [x] STD-511's acceptance check holds on the platforms it names.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins each corrected behaviour (ADR-0482); none needs `TestCategory=Integration`.
- [x] Every new test is platform-neutral, or pinned per platform with `[OSCondition]` (root `CLAUDE.md`, "Tests pass on Windows, Linux and macOS").
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Measured with curlimages/curl:8.24.0 in Docker against loopback mocks (2026-12-19) and fixed together (ADR-1667):
- STD-504: flush the destination after a successful upload; a flush failure is exit 55 with size_upload 0 (`FileProtocolHandler.ResultAfterClose`); only a failed dispose stays exit 23. Test `FileUploadBufferedWriteFailureTests`.
- STD-505: telnet -m with a non-empty -T file: `operation aborted by callback` then `Timeout was reached` (confirmed: mock sending hello, tel.txt 10 bytes); empty declared upload or none keeps `Time-out`. `TelnetUploadReader.IsDeclaredEmpty`.
- STD-506: mock with IAC DO 24, WILL 1, DO 1f and a 10 byte upload: curl 8.24.0 prints `[0 30 10 40]` and sent WONT 24, DO 1, WILL 1f, SB NAWS (9 bytes), WILL/DO BINARY and SGA = 30 reply bytes. `TelnetOutbox.ReplyBytesSent` is added to RequestSize.
- STD-511: linuxserver/openssh-server 10.3: curl 8.24.0 prints `SSH: private key file ''` before `Trying`, then `libssh2 cryptography backend: openssl compatible`, no user line. `SshProtocolHandler` now does the same; BL-6889 had already given Windows the OpenSSL list, so the publickey-denied text matches on both platforms.
- Quality gates (Measure-CodeQuality -Library): File, Telnet, Ssh, Original.Protocol.Ssh all 0 failing members.

## Log

- 2026-12-18: Created.
- 2026-12-19: Backlog -> Doing. Criteria at claim: 552de14a 4ec3b752 2aedefa4 4f57db1d be179a8f 06ae493a c271975f efc6e1b7.
- 2026-12-19: Done (BL-6914).
- 2026-12-19: Doing -> Done. STD-504, 505, 506 and 511 fixed and measured against curl 8.24.0 (ADR-1667)
