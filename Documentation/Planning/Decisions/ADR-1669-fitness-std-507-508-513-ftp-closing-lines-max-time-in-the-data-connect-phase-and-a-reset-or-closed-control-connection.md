# ADR-1669: Fitness STD-507, STD-508 and STD-513: FTP closing lines, `-m` in the data connect phase, and a reset or closed control connection

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6915
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review of 2026-12-18 found three small FTP differences from curl 8.24.0. Each was re-measured on
2026-12-19 with `curlimages/curl:8.24.0` and `i81b4u/byo-curl:8.24.0-2026121601` against `curlreview/vsftpd:1` and a
PowerShell mock FTP server (control and passive data), and with Git for Windows' curl 8.22.0 for the Windows text.

- STD-507: `-I` on a directory, `-C 26` and `-r 26-` on a finished file, `-Q PWD -I`, `-r abc`, `--ftp-pret` and a
  refused `-Q "-DELE x"` all end without the `-v` lines curl closes with. curl writes `Remembering we are in directory`
  and `Connection #0 ... left intact` (`-I`, an already complete download; `-r 26-30` writes `ABOR` between them),
  `shutting down connection #0` alone for an unparsable range, `PRET command not accepted: 500` and `shutting down
  connection #0`, and `QUOT string not accepted: DELE x` and `left intact` for a refused post-transfer quote. A server that
  connects back to `-P -` before it answers `RETR` makes Linux's curl write `Ready to accept data connection from server`
  and `Connection accepted from server` right after the command, before the `150`, with no `Data conn was not available
  immediately`; the finding names Linux only for this item.
- STD-508: `-m` ending the transfer while a data connection's TLS handshake stalls says `connect timeout` (exit 28), as
  `--connect-timeout` already did (BL-6818), because curl's `Curl_timeleft` takes the nearer of `-m` and the connect timeout
  while connecting.
- STD-513: a control connection the server closed, read for a reply. Linux's curl 8.24.0 writes `response reading failed
  (errno: 11)` on every such read (greeting, `PWD`, a reused connection); curl 8.23.0 said 115, the `EINPROGRESS` of its
  connect (BL-6472), which 8.24.0's last receive replaced with `EAGAIN`. A reset, which Windows gets on a reused
  connection because the command sent to the closed socket is answered with `RST`, says `Recv failure: Connection was
  reset` there. `-v` writes the failure's text and then `closing connection #0` before the connect phase is over, and
  `shutting down connection #0` after it, a reused connection included.

## Decision

- The early returns of the download path write curl's closing lines: `-I` on a directory and an already complete download
  report the remembered directory then the left-intact line (the latter with `ABOR` between them for a bounded range), a
  refused post-transfer quote echoes `QUOT string not accepted: <command>` before the left-intact line, `--ftp-pret` and
  an unparsable `-r` end as a failure that shuts the connection down (the range one echoing nothing, as curl does).
- `FtpDataConnectLimit` takes `-m`, counted from the operation's start, as a second bound on the data connect phase, and
  reads the clock for `Expired`, so a `-m` watchdog that cancels the transfer first is still the phase running out.
  The result echoes `connect timeout` and `shutting down connection #N`.
- A read that fails with a reset is told from one the server ended: `FtpControlChannel.ReadFailedByReset`, true when the
  `IOException` carries `SocketError.ConnectionReset`. A reset says `Recv failure: Connection was reset` on Windows and
  `Recv failure: Connection reset by peer` elsewhere (the C library's words); anything else says `response reading
  failed (errno: N)` with N now 11 on Linux and 35 on macOS (`EAGAIN`, not measured there), 0 on Windows as before. The
  closing line is `closing connection` until the connect phase has finished (or a kept connection skipped it) and
  `shutting down connection` after.
- The Linux order of the active-mode accept lines is `FtpProtocolHandler.AcceptsDataConnectionBeforeTransferReply`, a
  seam the engine sets off Windows (`!OperatingSystem.IsWindows()`) and the library leaves `false`, so Windows runs both
  orders in tests and no existing test changes with the host. With it set, the server's data connection is accepted while
  the transfer command's reply is awaited and its lines written at once; when the reply came first the lines stay after
  `Getting file with size` as before.

## Consequences

- IMAP, POP3 and SMTP share the Linux errno 115 that curl 8.24.0 no longer prints (their `ResponseReadingFailed` tests
  pin 115); each needs its own measurement and is not changed here.
- macOS uses the Linux order of the accept lines and errno 35 on the same reasoning (OpenSSL build, `poll`); neither was
  measured there.
