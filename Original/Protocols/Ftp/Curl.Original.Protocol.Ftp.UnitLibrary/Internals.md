# Curl.Original.Protocol.Ftp.UnitLibrary: internals

How this project works, by type and feature. Its rules are in `CLAUDE.md` beside this file.

Phase 2.

FTP with a separate control and data channel. `FtpProtocolHandler` serves `ftp` and
`ftps` downloads and directory listings in passive mode (`EPSV`, then `PASV`), as ADR-0323
records, or in active mode under `-P` (`EPRT`, then `PORT`, and `--disable-eprt`; a `-P`
address that is not local is bound once more on the control connection's address and still
announced, with curl's `-v` line, ADR-0107; a host name is resolved through the injected
`IDnsResolver` and its first address used, ADR-0108, after the injected
`INetworkInterfaceLookup` finds no interface of that name, ADR-0110; a listener with a
`RefusalBeforeListening`, as under a tunnel, ends it with exit 30 before any of that, ADR-1829), honouring
`-r`, `-C` and `-I` (ADR-0323's BL-438 addendum; a download from the start whose `SIZE`
answers 0 treats the size as unknown and reads the data to its end, BL-6980, while `-C`, `-I`
and a range that does not start at 0 take the 0 as the size. A whole file is read to the end of its data and a count
other than the one `SIZE` or the `150` announced, `(0 bytes)` included, fails with exit 18, while a download with
an offset or a byte limit stops at the size, curl 8.24.0, BL-7016), `--max-filesize` through `SIZE`, or
part-way when the size is unknown (BL-638), `-z` and `-R` through `MDTM`
(`FtpTimeCondition`, `FtpModificationTime`, ADR-0323's BL-637 addendum), and uploads `-T` with `STOR`, or `APPE`
for `-C` or `-a` (ADR-0323's BL-439 addendum; `-a`, BL-633), converting LF to CRLF under `--crlf`, and for an ASCII upload off Windows
(`FtpUploadLineEndings`, BL-1957), writes an ASCII download's (a listing, `-B`, `;type=a`)
CRLF and lone CR as LF off Windows (`FtpDownloadLineEndings`, ADR-0905, BL-3553),
sends `TYPE A` under `-B` or a `;type=a` URL suffix (`FtpTypeCode`; an ASCII download sends no
`SIZE` or `REST`, BL-633, and a download under `--ignore-content-length` no `SIZE`, BL-1982), and honours `--disable-epsv`,
`--no-ftp-skip-pasv-ip`, `--ftp-method`, `--ftp-create-dirs`, `-l`, `-X` (sent in place of `LIST` or `NLST` for a
listing, never for a file download, BL-3165) and `-Q`
(ADR-0323's BL-436 addendum), and `--ftp-account` (`ACCT` after a `332` to `USER` or
`PASS`; anything but `230` is exit 11), `--ftp-alternative-to-user` (sent once after a
refused `USER` or `PASS`) and `--ftp-pret` (`PRET RETR <file>`, `PRET LIST`/`NLST` or
`PRET STOR <file>` before the first of `EPSV`/`PASV`, never in active mode; anything but
`200` is exit 84 with no `QUIT`), as curl 8.21.0 was measured to (BL-635). A user name or
password, `--ftp-account` or `--ftp-alternative-to-user` command holding a byte below 0x20 is
exit 43 before the command is built, with no `QUIT`; credentials are refused before any
command is sent, as curl 8.22.0 does (BL-2162). TLS: `ftps://` is TLS from the first byte, and `--ssl`,
`--ssl-reqd` and `--ftp-ssl-control` upgrade `ftp://` with `AUTH`, then `PBSZ` and `PROT`
(ADR-0102 and its BL-437 addendum); a refused `PROT P` is exit 64 with no `QUIT` on `ftps://` and under `--ssl-reqd`, and goes on in plaintext only under `--ssl` on `ftp://`, as curl 8.23.0 does (upstream test1790, BL-6259); under `--ftp-ssl-ccc` `CCC` follows `PROT`, a 5xx keeps
TLS, and any other reply clears it through `IConnection.ClearTlsAsync` (plain text after it on
the OpenSSL build, exit 81 with no `QUIT` on the Schannel build, ADR-0280, BL-636). Time limits (BL-512): the handler reports
`ReportTransferStarted` once the connect phase is over (ADR-1766), so the runner's `-m` watchdog
(ADR-0117) says `Connection timed out` while it logs in and `Operation timed out` after, and
`FtpConnectPhaseLimit` holds the greeting, login, `PBSZ`, `PROT` and `PWD` to
`--connect-timeout` (300 s when not given): exit 28 with `server response timeout`, or `Connection timed out`
in the control TLS handshake. The control connection's `Established connection` line is written when the
connect phase ends, and a `PROT P` data connection's after its handshake (ADR-1766, BL-7052). A passive data connection is dialled on the control connection's peer address, never on the URL's name again, unless a `--connect-to` entry gave the control connection its host, which the data connection then takes too, or a proxy is asked for the URL's host; `-v` names it by the host the control connection connected to (BL-7468). An active one's TLS handshake starts once its accept lines are written, before or after the `150`; one a time limit ends is `Operation timed out after N milliseconds with 0 out of S bytes received`. A download with
nothing left to fetch under `-r` sends `ABOR` and reads no reply; one of unknown size that ends short of its range
sends no `ABOR`. A `PROT P` data connection is ended by `close_notify` and then read until the server closes it,
for at most 2 s (ADR-0891, BL-7253); after `ABOR` it is closed without that wait. A data handshake a transfer never used is cancelled before its connection closes. `-v` and
`--trace` (BL-930, BL-931): every control command and reply line is reported
as a header, curl's `* ` lines about the data connection and the transfer as info lines, and
every data-connection byte as data. `-D` (BL-1131, ADR-0329): the same reply lines
are written byte for byte to `ITransferContext.DumpHeaderOutput`, which
`-i` never prints; a refused write is exit 23. No `QUIT` is ever sent: a session ends by handing the control connection to the connection cache (`FtpKeptConnection`, whose `ShutDownAsync` sends nothing, and whose `SecuredControl` holds the TLS `AUTH` put on it with the chain a certificate check judges before a reuse, ADR-1715) or by closing it, as curl 8.24.0 does (ADR-1646). Curl's own diagnostic log (`--log-level`, ADR-0222,
BL-924): `FtpDiagnosticLog` writes component `ftp` from `ITransferContext.DiagnosticLog` -
the failure that ends a session as `error` with its `CurlExitCode`, the EPSV-to-PASV and
EPRT-to-PORT fallbacks, a skipped `227` address, a refused `AUTH` or `PROT P` that leaves plaintext and an
ignored `*` quote as `warning`, login, TLS, directory reached, data connection and
transfer start and end as `info`, and each command and reply as `verbose`, the argument
of `PASS` and `ACCT` never; both connect targets carry the log on. For wildcard downloads
(BL-2476, ADR-0613), `FtpFileListParser` turns a `LIST` reply into `FtpFileListEntry` values
as curl 8.22.0's `lib/ftplistparser.c` does (Unix `ls -l` and DOS formats; malformed is exit
87, and so is the 100001st selected entry, with `FailureInfo` the verbose line `Reached maximum number of dir entries (100000)`, as 8.24.0 does, BL-6802), and `FtpWildcardPattern` matches names as the platform's curl does: curl's own `Curl_fnmatch`
on Windows, and through `FtpWildcardMatcher` glibc's `fnmatch` on Linux (`FtpGlibcBracket`) or macOS
libc's (`FtpAppleBracket`), with `FtpSystemFnmatch` and `FtpWideCharacterClass` (BL-2480). With
`FtpProtocolHandler.WildcardHooks` set (`IFtpWildcardHooks`; `FtpDownloadEveryMatch` is
libcurl's default), a download URL whose last part is a pattern lists the directory and
downloads each match on the same connection, calling the match, chunk-begin and chunk-end
hooks as curl 8.22.0's `wc_statemach` does (BL-2478, ADR-0615); libcurl wires them in BL-2420. Under `-f` (not `--fail-with-body`) both connect targets set `ConnectTarget.FailsOnHttpErrorStatus`, and the connector ends a CONNECT refused with 400 or above with exit 22, which the handler passes on (BL-7588, ADR-2035; a refused `EPSV` data CONNECT still falls back to `PASV`). A data connection's CONNECT through an HTTP proxy resets `%{http_code}` to 000 until the next reply, so a tunnel that is refused, broken or stalls until `-m` or `--connect-timeout` reports 000, and a SOCKS proxy keeps the control connection's code (BL-7599, BL-7634, ADR-2037); a control connection that cannot be opened writes `closing connection #N` (BL-6083). `FtpProtocolHandler.ConnectOnlyAsync` runs only the connect phase (greeting, `AUTH`, login, `PBSZ`, `PROT`, `CCC`, `PWD`) and hands back the open control connection in an `FtpConnectOnlyOutcome`, libcurl's `CURLOPT_CONNECT_ONLY` 1 for `ftp://` (BL-2705). `FtpProtocolHandler.StopsBeforeEntryPath` makes a new control connection wait after the login without sending `PWD` until the transfer is cancelled or the connect phase times out, the debug build's `CURL_FTP_PWD_STOP`, which only the conformance harness turns on (BL-2636, ADR-0687). `FtpProtocolHandler.AcceptsDataConnectionBeforeTransferReply` (the engine sets it off Windows) accepts an active-mode data connection while the transfer command's reply is awaited and writes its `Ready to accept` and `Connection accepted` lines at once, as Linux's curl 8.24.0 does; left `false` they follow `Getting file with size` (STD-507, ADR-1669). A control read that fails with a reset (`FtpControlChannel.ReadFailedByReset`) says `Recv failure: ...`, any other unreadable reply `response reading failed (errno: N)`, each echoed before `closing connection` (connect phase) or `shutting down connection` (after it, a kept connection included, STD-513). `FtpDataConnectLimit` holds a data connection's connect phase to the nearer of `--connect-timeout` and what is left of `-m` (STD-508). The dial itself is held to it too (ADR-1738): a passive dial still running `--connect-timeout` after it began ends with exit 28 `Connection timeout after N ms` (no `PASV` after an `EPSV` dial that timed out). Once an HTTP proxy has been sent the data connection's CONNECT it says `Proxy CONNECT aborted due to timeout` instead: under `PASV` that is the failure, and after `EPSV` it falls back, sends `PASV` and ends at once with `server response timeout` (BL-7635), and an active-mode accept waits the shorter of the accept timeout and `--connect-timeout` from the answered `EPRT`/`PORT`, ending with exit 12; with the transfer command still unanswered then, a `--connect-timeout` that ran out leaves no wait for the reply, so `FTP response timeout`, `control connection looks dead`, `shutting down connection #N` and `%{response_code}` 000 follow at once. Still to come: the other FTP-only options.

**URL schemes:** `ftp`, and `ftps` for a handler built with a listener and a TLS provider.

This library may reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing
else horizontal. Referencing another protocol library is a build break, and
`Curl.Protocol.Abstractions.UnitTests` fails if one appears.

Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`,
`IConnectionListener`, `ITlsProvider`, `IDnsResolver` and `INetworkInterfaceLookup` so the tests in the matching `.UnitTests` project
can drive this code from a recorded byte stream with no network.

Measure curl before pinning a new command or message:
`Record-CurlExchange.ps1 -Ftp` serves one scripted FTP session, with `-FtpReply
'VERB=reply'` overrides (several for one verb are answered in turn; `{DATAPORT_HI}` and
`{DATAPORT_LO}` stand for the data port in a `227`) and `-FtpData` for the file (served
from the last `REST` offset, and for `LIST` and `NLST`), and writes `transcript.txt`, with
the bytes curl uploads on a `STOR` or `APPE` data connection in `upload.bin`. It dials back
to the address `EPRT` or `PORT` names, answers `AUTH` by serving TLS (curl needs `-k`),
serves TLS data after `PROT P`, clears TLS after a `CCC` reply below 500, serves implicit FTPS with `-Tls`, and `-FtpIdleMilliseconds`
keeps the control connection open for a long wait. The reply `STALL` (e.g. `USER=STALL`,
`GREETING=STALL`) answers nothing, and `-FtpDataHoldMilliseconds` holds a download's data
connection open after its bytes, to measure a stall (BL-512). `-ListenAddress` with `-Curl wsl.exe`
measures the Linux (OpenSSL) build from WSL, which cannot reach Windows' loopback (BL-474).

Wildcard names (upstream test2805, BL-6279): a matched file is requested as the directory plus
`FtpUrlPath.PercentEncode(name)` (curl's `curl_easy_escape`), so the decoding `FtpUrlPath.Parse` does hands the server the
listed name, a `%` in it included; a listed name holding a `/` is dropped before the match callback is asked, as curl 8.23.0's
`ftp_pl_insert_finfo` does.

Every `-v` line that says what became of the control connection (`left intact`, `shutting down`, `closing`) goes
through `FtpSession.ReportConnectionEnd`, which reports the transfer done to `ITransferProgress` first, so the meter's
last lines come before it. The transfer phase reports `ReportCountersReset` once, with its first command or, when it
sends none, as it ends: curl's `ftp_regular_transfer` calls `Curl_pgrsReset`, which draws a second zero row (BL-7215).
`FtpDataConnectEvents` passes the CONNECT reply head of the data connection on, so `-D` holds it too (BL-7458).
