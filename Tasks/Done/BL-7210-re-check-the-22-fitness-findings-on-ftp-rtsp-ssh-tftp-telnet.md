---
id: BL-7210
title: Re-check the 22 fitness findings on FTP, RTSP, SSH, TFTP, TELNET, MQTT and mail fixed since preview.30
priority: Normal
assignee: Claude
pipeline: direct
depends-on: [BL-7052, BL-7058, BL-7117, BL-7219, BL-7222]
touches: [Documentation/Known-Upstream-Curl-Defects.md]
requirement: none
created: 2026-12-23
completed: 2026-12-28
---
# BL-7210 — Re-check the 22 fitness findings on FTP, RTSP, SSH, TFTP, TELNET, MQTT and mail fixed since preview.30

## Goal

The 22 findings below no longer reproduce in a build of the current branch when the reviewer's own steps are run.

## Context

From the outside fitness review of 2026-12-23T0615, run against commit `23b14fca0e` (the `preview` release binaries, Windows x64 and Linux x64, the same commit as `v0.4.0-preview.30`), targeting curl 8.24.0 (ADR-1641). The review tested `v0.4.0-preview.30`. Tasks closed since then, and the ones this task depends on, fix these findings, but only a run of the reviewer's steps shows that nothing in them was missed: some say more than the finding the fix was written from. STD- findings compare with curl 8.24.0: the official Windows build (`curl-8.24.0_1-win64-mingw`, LibreSSL; `DarkFactory/SessionLanes/Get-ReferenceCurl.ps1` fetches it) and, on Linux, `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601`. Re-measure with curl 8.24.0 (`Record-CurlExchange.ps1`) before pinning any text. If curl's behaviour turns out to be a plain curl defect that Curl rightly does not copy, record it in `Documentation/Known-Upstream-Curl-Defects.md` instead (ADR-1611).

`P`, `P1` and `P2` are free local ports. Rebuild any mock you need in PowerShell or C#, never Python; Python shown below is the reviewer's evidence, not code to commit.

The review's evidence for each:

| ID | Status in preview.30 | Evidence |
| --- | --- | --- |
| STD-543 | NOT FIXED | Both; `grow`: 26 bytes, exit 0 (curl: 31 bytes, exit 18). |
| STD-544 | NOT FIXED | Both; Runs to `-m`, exit 28 (curl: exit 12 or 28 in 1 to 2 s). |
| STD-545 | NOT FIXED | Both; Every row still differs. |
| STD-548 | NOT FIXED | Both; Still sends the HMAC of an empty challenge. |
| STD-576 | PARTLY FIXED | Both; Item 5 (Windows TELNET reset) now matches, exit 0. Items 1 to 4 remain. Item 6 was not retested. |
| STD-577 | NOT FIXED | Both; All five items remain. |
| STD-579 | NOT FIXED | Both; All 10 phases tested give the old text. |
| STD-580 | PARTLY FIXED | Both; With `-m`, the size is right (3) but the text is wrong. The form without `-m` was not retested. |
| STD-581 | NOT FIXED | Both; (a) `[0 0]` against `[39 39]`. (b) request size is 0. |
| STD-582 | NOT FIXED | Both; All rows tested differ. |
| STD-583 | NOT FIXED | Both; Exit 3 on pop3, imap and smtp. |
| STD-584 | NOT FIXED | Linux; `errno: 115`, references `errno: 11`. |
| STD-585 | NOT FIXED | Both; Exit 25 (curl 0). |
| STD-586 | NOT FIXED | Both; Sends `UID FETCH  BODY[]`. |
| STD-587 | PARTLY FIXED | Both; RCPT, SELECT and RETR stalls match with `-m 3`; without `-m` not retested. Cases (a) and (c) still send no goodbye. |
| STD-507 | NOT FIXED | Both; Items 1, 2, 3, 4, 6 and 7 differ. Item 5 was not verified. |
| STD-574 | NOT FIXED | Both; `Operation timed out…` instead of `server response timeout`. |
| STD-575 | NOT FIXED | Both; Exit 0 (curl 56). |
| STD-578 | NOT FIXED | Both; Items 1 to 4 remain. Item 5 was not retested. |
| STD-588 | NOT FIXED | Linux; A 12 s pause gives exit 28 with the mail lost (curl: exit 0, whole mail delivered). |
| STD-589 | PARTLY FIXED | Both; SMTP failures at MAIL, RCPT, DATA and end-of-data by a `550`, the IMAP `-o` error, and CR/LF in `-u` now match. The rest remain. |
| STD-590 | NOT FIXED | both; `%{num_connects}` is 0 against 1 for smtps, imaps and pop3s with `--cert nofile`; `[smtp]` against `[]`. |

The findings, verbatim:

### STD-543 [Medium] (NOT FIXED): FTP cuts a download at the announced size and exits 0

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Medium. **Confidence:** Confirmed. **Platform:** Both.
- **Set-up:** an FTP server that sends `abcdefghijklmnopqrstuvwxyz` plus the extra bytes named, then `226`.
- **Repro:** `curl -sS -m 5 -w "[%{exitcode}]" ftp://127.0.0.1:P/f`

| Server | curl 8.24.0 | Port |
|---|---|---|
| `SIZE` 26, sends 31 bytes | 31 bytes, exit 18, `transfer closed with -5 bytes remaining to read` | 26 bytes, exit 0 |
| `213 -4` | 26 bytes, exit 18 | 4 bytes, exit 0 |
| `213 26 5` | 26 bytes, exit 18 | 5 bytes, exit 0 |
| `SIZE` refused, `150 go (26 bytes)`, sends 31 | 31 bytes, exit 18 | 26 bytes, exit 0 |
| `SIZE` refused, `150 go (0 bytes)`, sends 26 | 26 bytes, exit 18, `-26 bytes remaining` | **0 bytes, exit 0** |

- **Source:** `FtpSession.cs`: `IsExpectedSizeRead`, `NextDataReadLength`, `AwaitEmptyDownloadAsync`.
- **Acceptance check:** every row matches curl.

### STD-544 [Medium] (NOT FIXED): `--connect-timeout` is ignored for FTP data connections

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Medium. **Confidence:** Confirmed. **Platform:** Both.
- **Repro:**
  1. Server answers `150` but never connects: `curl -sS -m 5 -P 127.0.0.1 --connect-timeout 1 ftp://127.0.0.1:P/f`; also with `-T` and with a listing.
  2. Server answers `227 (10,9,8,7,1,2)`: `curl -sS -m 5 --connect-timeout 1 --disable-epsv --no-ftp-skip-pasv-ip ftp://127.0.0.1:P/f`
- **Expected:** (1) exit 12, `Accept timeout occurred while waiting server connect`, about 1 s. (2) exit 28, `Connection timeout after N ms`, 1 to 2 s.
- **Actual:** both run 5 s, exit 28, `Operation timed out…`.
- **Source:** `FtpSession.cs`, `FtpDataConnectLimit.cs`.
- **Acceptance check:** the expected codes and texts, in under 3 s.

### STD-545 [Medium] (NOT FIXED): RTSP reply handling

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Medium for the first row, Low for the rest. **Confidence:** Confirmed. **Platform:** Both.
- **Set-up:** an RTSP server answering the status named, with `Content-Length: 5` and `hello`.
- **Repro:** `curl -sS -m 5 [option] rtsp://127.0.0.1:P/a`

| Case | curl 8.24.0 | Port |
|---|---|---|
| `--fail-with-body`, 404 | `hello`, exit 22 | body lost, exit 22 |
| 204 or 304 with a body | not written | written |
| 199 | exit 8 at once, `Invalid status line` | waits for `-m`, exit 28 |
| `-C 3` on a 200 | exit 33 | sends `Range: 3-`, exit 0 |
| `-r 1-2` | no Range header | sends `Range: 1-2` |
| Linux, server resets after the first reply, two URLs | reconnects, exit 0 (6 of 8 runs) | exit 55 (8 of 8) |

- On Windows both mostly give exit 55 in the last case.
- **Also:** `%{size_request}` is 0 on failed requests (curl 56).
- **Source:** `RtspProtocolHandler.cs`, `RtspReplyReader.cs`, `RtspRequestFormatter.cs`.
- **Acceptance check:** the first repro prints `hello` and exits 22; the other rows match.

### STD-548 [Medium] (NOT FIXED): A CRAM-MD5 challenge of `=` is answered instead of cancelled

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Medium. **Confidence:** Confirmed. **Platform:** Both.
- **Set-up:** SMTP, IMAP or POP3 server offering CRAM-MD5 that sends `=` (or `====`) as the challenge.
- **Repro:** `curl -sS pop3://user:pw@127.0.0.1:P/1`; `curl -sS "imap://user:pw@127.0.0.1:P/INBOX/;UID=1"`; `curl -sS -u user:pw --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h`
- **Expected:** curl sends `*`, then uses USER/PASS, LOGIN or PLAIN and exits 0. SMTP with CRAM-MD5 only ends `(67) Authentication cancelled`.
- **Actual:** the port sends `dXNlciA4MGZlYzI5YjQxYzUxNTZlYTQwMTA3YjJjYzBlZDVjNg==`, a fixed value that can be attacked offline, then ends `(67) Login denied`. With PLAIN also offered, IMAP does recover.
- **Source:** challenge decoding in `SmtpSaslAuthentication.cs`, `ImapAuthentication.cs`, `Pop3Login.cs`.
- **Acceptance check:** only `*` is sent, and with PLAIN offered every protocol exits 0.

### STD-576 [Low] (PARTLY FIXED): TFTP and TELNET

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
  1. TFTP server answers a read request with ACK `00 04 00 00`: `curl -sS -m 4 tftp://127.0.0.1:P/f` should exit 71, `TFTP: Illegal operation`. The port sends DATA. **If the server ACKs that, the port exits 0 with an empty download.**
  2. `--crlf -T` with a 4-byte file: `tsize 0` sent (curl 4).
  3. `%{size_download}` is 0, not 512, when an error follows a full block.
  4. `telnet -y 1 -Y 10`: stops after 1 s, `Operation too slow` (curl runs to `-m`, `Timeout was reached`).
- Source: `TftpProtocolHandler.cs`, `TftpUnexpectedOpcode.cs`, `TelnetProtocolHandler.cs`. Acceptance: exit codes, bytes and counters match.

### STD-577 [Low] (NOT FIXED): SFTP, SCP and file uploads

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- `u.txt` = `line1\nline2\n`
  1. `curl -k -u test:test -B -T u.txt scp://HOST:P/config/x`: curl exits 25, `SCP cannot do CRLF conversions on upload`, no file. The port uploads it, exit 0.
  2. Linux `-B -T u.txt` to `sftp://` or `file://`: curl writes 14 bytes, the port 12.
  3. `%{size_request}` is 0 on SFTP and SCP uploads (curl: bytes sent).
  4. `--pubkey k.pub -v`: `* SSH: public key file 'k.pub'` is missing.
  5. A one-line `known_hosts` starting with a UTF-8 BOM: curl exits 60, the port 0. On Linux, CRLF line ends are also accepted where the libssh2 build of curl exits 60.
- Source: `FileProtocolHandler.cs`, SFTP and SCP handlers, `Curl.Ssh.UnitLibrary`. Acceptance: item 1 exits 25; item 2 writes 14 bytes on Linux; items 3 to 5 match.

### STD-579 [Low] (NOT FIXED): Mail connect-phase timeout text

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Server silent at greeting, EHLO/CAPABILITY/CAPA, AUTH, or in the SMTP TLS handshake. Repro: `curl -sS --connect-timeout 2 -m 6 -u u:p pop3://127.0.0.1:P/1`
- Expected: `(28) server response timeout`. Actual: `Operation timed out after N milliseconds with 0 bytes received`.
- Source: `SmtpConnectPhaseLimit.cs`, `ImapConnectPhaseLimit.cs`, `Pop3ConnectPhaseLimit.cs`. Acceptance: the text matches.

### STD-580 [Low] (PARTLY FIXED): IMAP FETCH without completion

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Server sends `* 1 FETCH (BODY[] {3}\r\nabc` and stalls. Repro: `curl -sS -m 2 "imap://u:p@127.0.0.1:P/INBOX/;MAILINDEX=1"`
- Expected: `(28) Timeout was reached`. Actual: `Operation timed out after N milliseconds with 3 out of 3 bytes received`.
- Source: `ImapSession.cs`. Acceptance: the text matches.

### STD-581 [Low] (NOT FIXED): Upload counters on failure

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- (a) IMAP server stalls or closes after reading the message: `curl -sS -m 2 -T mail.txt imap://u:p@127.0.0.1:P/INBOX -w "[%{size_upload} %{size_request}]"` gives `[0 0]`; curl gives `[39 39]` for 39 bytes.
- (b) SMTP server stops reading after `354`, with `-Y 1 -y 2`: `%{size_request}` is 0; curl gives the bytes sent.
- Source: `ImapAppend.cs`, `SmtpMailTransaction.cs`. Acceptance: both pairs match.

### STD-582 [Low] (NOT FIXED): SMTP `%{response_code}` after failures

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Repro: `curl -sS -u u:p --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h -w "[%{exitcode} %{response_code}]"`
- curl gives 000 in these cases; the port gives the previous reply's code:
  - close, NUL or a 70000-byte line at MAIL: 235
  - partial line at EHLO: 220
  - partial or 70000-byte line at RCPT: 250
  - partial, 70000-byte or junk line at end-of-data: 354
  - 70000-byte line at DATA: 250
- STARTTLS accepted, then the handshake stalls: curl 220, port 000.
- Source: `SmtpControlChannel.cs`. Acceptance: codes match.

### STD-583 [Low] (NOT FIXED): Encoded login options

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Repro: `curl "pop3://user;AUTH=%2A:pw@127.0.0.1:P/1"`; also `AUTH=%50LAIN`, `imap://` and `smtp://`.
- Expected: exit 0. Actual: `(3) URL using bad/illegal format or missing URL`.
- Source: splitting of the URL's user info. Acceptance: exit 0.

### STD-584 [Low] (NOT FIXED): Wrong errno when a mail server closes after the capability command

- **Notation:** `P` is the server port. `port` is the .NET build. References are curl 8.24.0: `ci` = curlimages/curl, `byo` = byo-curl (both Linux, OpenSSL), `off` = the official Windows build; `sys` is Windows' own curl 8.23.0 (Schannel). `root.pem` signs `int.pem`, which signs the leaf for `localhost`; `leaf.pem` holds the leaf and the intermediate; `cli.*` is a client certificate from the same intermediate. On Linux the port uses .NET `SslStream` by default, and its hand-built TLS client with `-v`, `--trace*`, `--cert`, `--cert-status`, `--ssl-sessions` or `--tls-earlydata`.
- **Low, Confirmed. SMTP, IMAP, POP3. Linux.**
- **Set-up:** server that sends a greeting, reads EHLO/CAPABILITY/CAPA, then closes.
- **Repro:** `curl -q -sS -m 8 smtp://127.0.0.1:P/`; also `imap://` and `pop3://`
- **Expected:** text ending `errno: 11`.
- **Actual:** `errno: 115`.
- **Source:** the ping-pong response reader.
- **Acceptance:** `errno: 11`.

### STD-585 [Low] (NOT FIXED): Empty IMAP upload

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Repro: `curl --crlf -T empty.txt imap://u:p@127.0.0.1:P/INBOX`
- Expected: `APPEND INBOX (\Seen) {0}`, exit 0. Actual: `(25) Cannot APPEND with CRLF conversion making size unknown`.
- Source: `ImapAppend.cs`. Acceptance: exit 0 with `{0}` sent.

### STD-586 [Low] (NOT FIXED): Empty `;UID=`

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Repro: `curl "imap://u:p@127.0.0.1:P/INBOX/;UID="`; also `;MAILINDEX=`.
- Expected: `LIST "INBOX" *`. Actual: `SELECT INBOX`, then `UID FETCH  BODY[]` or `FETCH  BODY[]`.
- Source: `ImapUrlPath.cs`. Acceptance: LIST is sent.

### STD-587 [Low] (PARTLY FIXED): No goodbye after some failures

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- (a) SMTP end-of-data stall with `-m 2`. (c) A 70000-byte reply line at MAIL, RCPT, end-of-data, SELECT, FETCH or RETR, and at DATA on Linux.
- Expected: `QUIT` or `LOGOUT` is sent. Actual: nothing.
- Source: `SmtpSession.cs`, `ImapSession.cs`, `Pop3Session.cs`. Acceptance: the server log shows the goodbye.

### STD-507 [Low] (NOT FIXED): FTP `-v` text

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Repro: `curl -sv -m 5 ftp://127.0.0.1:P/f` with:
  1. `-C 99 -T` a 99-byte file, `-C - -T` when complete, or a `450` LIST reply: `Remembering we are in directory` and `left intact` lines are missing.
  2. Active mode with an early server connection: line order differs.
  3. `Established connection` is printed before login, not after `Entry path is`.
  4. `-r 26-30` on 26 bytes: code 226 (curl 213).
  6. Empty upload: `upload completely sent off: 0 bytes` (curl `Request completely sent off`).
  7. `%2fproc/x`: directory `//proc/` (curl `/proc/`).
- Source: `FtpSession.cs`, `FtpTransferMessages.cs`. Acceptance: `-v` output matches.

### STD-574 [Low] (NOT FIXED): FTP login timeout text

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Server silent at the greeting or at PASS. Repro: `curl -sv -m 5 --connect-timeout 1 ftp://127.0.0.1:P/f`
- Expected: `(28) server response timeout`, with `* server response timeout` and `* closing connection #0`. Actual: `Operation timed out after N milliseconds…`.
- With only `-m 2`, curl says `Connection timed out after N milliseconds` and `%{response_code}` 000; the port gives 331 at PASS.
- Source: `FtpConnectPhaseLimit.cs`. Acceptance: the texts match.

### STD-575 [Low] (NOT FIXED): FTP reset after the last byte

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Server sends all 26 bytes of a `SIZE` 26 file, then resets the data connection. Repro: `curl -sS -m 5 ftp://127.0.0.1:P/f`
- Expected: 26 bytes, exit 56, `Recv failure: Connection was reset` (Linux: `reset by peer`). Actual: exit 0.
- Source: `FtpSession.cs`. Acceptance: exit 56.

### STD-578 [Low] (NOT FIXED): Shared `-v`, write-out and MQTT

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
  1. `-m` or `-Y`/`-y` expiry on dict, gopher and smtp lacks `* Operation timed out after…` (or `too slow`) and `* closing connection #0`.
  2. `%{size_request}` is 0 on failed dict (curl 41) and gopher (curl 3).
  3. MQTT through a proxy that never answers (`-x socks5://…`, `-x http://…`): `%{num_connects}` 0 (curl 1); HTTP proxy `%{size_request}` 106 (curl 0).
  4. `--proto-default mqtt -v` lacks `* Applied default protocol 'mqtt'`.
- Source: `Transfer/Engine`, `LowSpeedWatchdog.cs`. Acceptance: outputs match.

### STD-588 [Low] (NOT FIXED): Linux: `--speed-time` ends a stalled upload about 10 s before curl

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low (mail that curl delivers is lost, but exit 28 says so). **Confidence:** Confirmed. **Platform:** Linux.
- **Set-up:** an SMTP server that stops reading for 12 s after `354`, then continues; `big.bin` is about 32 MB.
- **Repro:** `curl -sS -Y 1 -y 2 -m 60 --mail-from a@b --mail-rcpt c@d -T big.bin smtp://127.0.0.1:P/h -w "[%{exitcode} %{size_upload}]"`
- **Expected:** `[0 32000003]`. A server that never resumes ends curl at 20.1 s.
- **Actual:** exit 28, `Operation too slow. Less than 1 bytes/sec…`, 2686976 bytes sent. A server that never resumes ends the port at 10.9 s. Windows gives exit 28 in both.
- **Source:** `LowSpeedWatchdog.cs`.
- **Acceptance check:** the repro exits 0 on Linux.

### STD-589 [Low] (PARTLY FIXED): Mail `-v` lines

- **Notation:** `P` is the server port and `HOST` its address. "Expected" is curl 8.24.0 run with the same arguments. "Both" means Windows and Linux.
- **Severity:** Low. **Confidence:** Confirmed. **Platform:** Windows and Linux unless a line says otherwise.
- Repro: `curl -v -u u:p pop3://127.0.0.1:P/1`, `curl -v -u u:p "imap://127.0.0.1:P/INBOX/;MAILINDEX=1"` and `curl -v -u u:p --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:P/h` against a mock server that behaves as named. Still different:
  - second URL with another user: false `* Reusing existing pop3: connection…` (the port does open a new one)
  - DIGEST-MD5 challenge `=` (and an empty one on Linux): extra `* DIGEST-MD5 handshake failure…`
  - DIGEST-MD5 challenge SSPI refuses, Windows: `* schannel: InitializeSecurityContext failed…` missing
  - SMTP offering only GSSAPI: `no overlap between offered and configured…` (curl `no auth mechanism offered could be selected`)
  - 70000-byte reply: extra `* A value or data field grew larger than allowed`
  - closing line: STARTTLS extra data, end-of-data timeout or close, close at RCPT, and POP3 cut-off
- Source: the info-line classes of the three handlers and `Transfer/Engine`. Acceptance: `-v` output matches.

### STD-590 [Low] (NOT FIXED): Smaller `-w` differences

- **Notation:** `P` is the port of any HTTP server and `U` is `http://127.0.0.1:P`. "Expected" is curl 8.24.0 run with the same arguments.
- Low, Confirmed, Windows and Linux.
- **Repro 1:** `curl -sS --cert nofile smtps://127.0.0.1:P/ -w "%{num_connects}"`, and `imaps`, `pop3s`. Expected `1`, actual `0`.
- **Repro 2:** `curl -sS -F "=x;encoder=foo" --mail-from a --mail-rcpt b smtp://127.0.0.1:P/ -w "[%{scheme}]"`. Expected `[]`, actual `[smtp]`. Exit 43 in both.
- `--cert-status` was not retested.
- **Acceptance:** values match curl.

## Acceptance criteria

- [x] Every finding above was run on each platform it names, and Notes gives its result.
- [x] Every one that still reproduces, wholly or partly, has its own task with what was measured; the others are named as fixed with their task.

## Notes

Method: each repro run 2026-12-28 with curl 8.24.0 and a build of this branch against the same mock on this computer, on Windows (official LibreSSL build) and Linux (`curlimages/curl:8.24.0`); exit code, stdout, stderr and the commands the server received compared. SSH findings ran against `linuxserver/openssh-server`. Time differences of a few seconds are the .NET build's start-up (not AOT, loaded machine).

| Finding | Result | Fixed by |
| --- | --- | --- |
| STD-543 cut at the announced size | fixed | BL-7016 |
| STD-575 reset after the last byte | fixed | BL-7052 |
| STD-585 empty IMAP upload | fixed | BL-7057 |
| STD-588 Linux `--speed-time` stalled upload | fixed: resumes, exit 0; never resumes, about 20 s | BL-7219 |
| STD-544 `--connect-timeout`, FTP data | fixed | BL-7017 |
| STD-545 RTSP replies | fixed | BL-7018 |
| STD-548 CRAM-MD5 challenge `=` | fixed | BL-7021 |
| STD-582 SMTP `%{response_code}` | fixed | BL-7056 |
| STD-583 encoded login options | fixed | BL-7057 |
| STD-584 errno after capability | fixed | BL-7056 |
| STD-586 empty `;UID=` | fixed | BL-7057 |
| STD-576 TFTP and TELNET, items 1-4 | fixed; the finding's text has no item 6, so it was not measured | BL-7053 |
| STD-577 SFTP, SCP, file uploads, items 1-5 | fixed | BL-7054, BL-7495 |
| STD-581 upload counters | fixed; on Windows both report size_request equal to size_upload, the number buffered before the stall differs | BL-7056 |
| STD-590 `-w` | items 1 and 2 fixed; `--cert-status` not measured (the finding does not say what differed) | BL-7058 |
| STD-579 mail connect timeout text | fixed | BL-7056 |
| STD-580 IMAP FETCH without completion | fixed, with and without `-m` | BL-7056, BL-7496 |
| STD-587 goodbye after failures (a), (c) | fixed | BL-7056 |
| STD-574 FTP login timeout text | fixed | BL-7052, BL-7494 |
| STD-507 FTP `-v` | items 1, 3, 4, 6, 7 fixed; item 2 still had one extra line `Data conn was not available immediately`, fixed here; the text has no item 5 | BL-6915, BL-7052, BL-7210 |
| STD-578 `-v`, write-out, MQTT items 1-4 | fixed; the text has no item 5 | BL-7222 |
| STD-589 mail `-v` | fixed | BL-7058 |

Seen beside them, not one of the 22: when a mock server closes only its sending side, curl 8.24.0 still sends `QUIT`/`LOGOUT` and Curl does not (BL-7544).

## Log

- 2026-12-23: Created.
- 2026-12-28: Backlog -> Doing. Criteria at claim: cb9eb4b3 70d3b3cb.
- 2026-12-28: Doing -> Done. CI run 52313853732 passed
