# Curl.Original.Protocol.Tftp.UnitLibrary: internals

How this project works, by type and feature. Its rules are in `CLAUDE.md` beside this file.

Phase 4.

Trivial File Transfer Protocol. The only UDP protocol in the set.

**URL schemes:** `tftp`

This library may reference `Curl.Protocol.Abstractions.UnitLibrary` and nothing
else horizontal. Referencing another protocol library is a build break, and
`Curl.Protocol.Abstractions.UnitTests` fails if one appears.

Never construct a `Socket`, `SslStream` or `HttpClient` here. The seam is
`IDatagramConnector`, which opens an `IDatagramChannel` (ADR-0005), not `IConnection`:
TFTP needs datagram boundaries and the server's reply port (its transfer identifier),
which a byte stream cannot express. The tests in the matching `.UnitTests` project drive
`TftpProtocolHandler` through a scripted fake channel with no network.

## What is implemented

- Download with curl 8.21.0's default read request (`tsize 0`, `blksize 512`,
  `timeout 6` when no time limit is given), OACK handling (ACK 0, then the acknowledged `blksize`;
  `TftpOptionAcknowledgement` rejects what curl 8.21.0's `tftp_parse_option_ack` rejects - a
  malformed pair, a `blksize` that is not 8 to 65464 or exceeds the one requested, a download's
  `tsize` of 0 - with exit 71 and curl's message, sending nothing, for both directions), ACKs sent to
  the endpoint the DATA came from, and every TFTP ERROR code mapped to curl's exit code
  and message (`TftpErrorMapping`).
  Once a transfer has started, the server's ERROR is answered with a bare four-byte ERROR whose
  error-code field is the last block acknowledged (download) or sent (upload); an ERROR as the
  first reply is answered with nothing (curl 8.24.0, BL-7133).
- Upload (`-T`) with curl 8.21.0's default write request (`tsize` = the upload's
  length before any line-ending conversion, or 0 when it cannot seek; `blksize 512`, `timeout` as for a download).
  `--crlf`, and off Windows a `netascii` upload (`-B` or `;mode=netascii`, not `;mode=octet`), sends each bare line
  feed as CRLF (curl 8.24.0, BL-7709). Each
  DATA block sent after the previous block's ACK to the endpoint that ACK came from, an
  OACK taken as ACK 0 with its `blksize`, and a zero-length last block when the length
  is an exact multiple of the block size (so an empty upload is one empty DATA 1).
- `--tftp-blksize` (`TftpBlockSize`), clamped to 8-65464 and sent as `blksize`; 0 or
  absent sends 512. The block size in force is 512 until an OACK grants another, so a
  server that answers with plain DATA is read in 512-byte blocks, as curl does.
- `--tftp-no-options` (`TftpNoOptions`): the read or write request is the file name
  and the mode alone, with no `tsize`, `blksize` or `timeout`.
- File name and mode (`TftpRequestFile`, BL-1238): a trailing `;mode=netascii` or
  `;mode=octet` is cut off the URL path and sets the mode; otherwise `-B`/`--use-ascii`
  (`UseAscii`) sends `netascii`, else `octet`. Only the path's first `/`, the RFC 3617
  separator, is dropped, so `tftp://h//271` asks for `/271` (BL-1979). The name is the path's percent-decoded raw
  bytes (`%E9` is the byte 0xE9; a malformed escape is kept as written). Once the channel
  is open and nothing sent, a decoded NUL is exit 3 `URL using bad/illegal format or
  missing URL`, a name and mode over 512 bytes with their framing exit 71 `TFTP filename
  too long`, and options that push the request past 512 bytes exit 71 `TFTP buffer too
  small for options`; each exit 71 message is also reported as a `-v` line. A channel
  that fails to open with exit 7 loses to the decoded NUL and the too-long name, as curl's
  UDP socket opens without contacting the server (GF-0050, BL-1980); a host that does not
  resolve still fails first.
- Retransmission and timeouts (`TftpDownload`, `TftpUpload`, `TftpRetrySchedule`,
  `TftpTimeLimits`), as curl 8.21.0's `tftp_set_timeouts` derives them: from the time
  left (`ConnectTimeout`, 300 s by default, or `MaxTime` if sooner; after the first
  DATA/ACK/OACK, what `MaxTime` leaves, else 15 s) come `retry_max` =
  clamp(seconds / 5, 3, 50) and `retry_time` = max(1, seconds / retry_max). The request's
  `timeout` option is `retry_time`, and the last packet is re-sent every
  `retry_time + 1` s. An unanswered RRQ or WRQ (sent `retry_max` times) ends with exit 7
  `Could not connect to server`; an ACK or DATA block re-sent `retry_max` times without
  an answer ends with exit 28 `Timeout was reached`; `MaxTime` passing ends with exit 28
  `Operation timed out after N milliseconds with M bytes received` (M is 0 for an
  upload). The first datagram pins the server's endpoint; one from anywhere else ends the
  transfer with exit 56 `Data received from another address` and the stranger is sent
  nothing. Every wait goes through `ITransferContext.TimeProvider`.
- Download only: a repeated last block is re-ACKed and not written twice.
- Download only: an OACK that arrives after DATA is answered with ACK 0 and the block
  count restarts, as curl 8.21.0's `tftp_rx` sets its block to 0, so the next DATA 1 is
  written as new data (BL-1666; measured: ACK 1, ACK 0, ACK 1, both blocks written).
- Download and upload: a datagram under four bytes re-sends the last packet (RRQ, WRQ,
  ACK or DATA) at once and counts a retry without moving the next scheduled re-send;
  whatever failure then ends the transfer says `Received too short packet` (curl keeps
  the first failure it noted; measured for a download at exits 7, 28, 56 and 68). Each
  one is reported as the `-v` line `Received too short packet`. A receive that fails with
  `SocketError.ConnectionReset` (Windows) or `ConnectionRefused` (Linux, macOS) - an ICMP
  port-unreachable for the datagram sent - is answered the same way
  (`TftpTimeLimits.RefusedReceive`, BL-1452), so a port where nothing listens ends with
  exit 7 `Received too short packet` once the retries run out.
- Download only: each receive may fill only the block size in force plus four bytes, as
  curl 8.21.0's `tftp_receive_packet` asks `recvfrom` for (BL-1668, ADR-0430). A longer
  DATA packet is cut to the block size on Linux and macOS and written; on Windows the
  receive fails with `SocketError.MessageSize`, answered as a datagram under four bytes
  (measured: nothing written, `Received too short packet`).
- Upload only: an ACK of the wrong block re-sends the last packet at once and counts a
  retry (one too many is exit 55 `tftp_tx: giving up waiting for block N ack`), without
  moving the next scheduled re-send. Before DATA 1, a re-send after an ACK is the WRQ's
  first four bytes, as curl sends. While block 0 is awaited (the WRQ's ACK, or the ACK
  after the block number wraps from 65535 to 0), an ACK of 65535 counts as the awaited
  one, as curl 8.21.0's `tftp_tx` accepts it for tftpd-hpa (BL-1326).
- Upload only: an OACK that arrives after DATA 1 is taken as curl 8.21.0 takes it: its
  `blksize` comes into force and the block count restarts, so the next DATA is block 1
  again, carrying the next bytes of the upload (nothing is re-read) at the new size.
  An OACK after the last block has gone sends an empty DATA 1.
- An opcode the transfer's state does not handle (`TftpUnexpectedOpcode`, BL-1435): before
  the server has answered, exit 71 `Internal error: Unexpected packet` after the `-v` line
  `tftp_send_first: internal error`; a download that has started ends with exit 71 - an
  ACK with `tftp_rx: internal error`, opcode 0, 1, 2 or 8 and up with `Internal error:
  Unexpected packet` noted before `tftp_rx: internal error`; an upload that has started
  notes `Internal error: Unexpected packet` (not for DATA) and `tftp_tx: internal error,
  event: N`, then waits on for its ACK. Opcode 0 or 7 as the first reply re-sends the request,
  and opcode 7 later is taken as a timeout. An ACK as a download's first reply, and DATA at
  any time during an upload, end the transfer with exit 71 `TFTP: Illegal operation` and no
  `-v` line, as curl 8.24.0 does (STD-576).
- The last `-v` line is `shutting down connection #N`, after a success, a failure, the retries running
  out or `-Y` ending the transfer, but `closing connection #N` when `-m` ended it, after the exit 28
  message as a line of its own (`HasEndedAtMaxTime`, measured with curl 8.24.0, BL-7546).
- `%{size_download}` or `%{size_upload}` holds the bytes moved however the transfer ended.
- Through an HTTP or HTTPS proxy (`ITransferContext.Proxy` of kind `Http`, `Http10` or
  `Https`), no datagram is sent: the optional `IConnector` connects to the proxy (TLS for
  `Https`, `IsForwardProxy` set), the MASQUE `connect-udp` request curl 8.21.0's Schannel
  build sends is written to it (`TftpMasqueRequest`; `https://` in the request line for an
  HTTPS proxy), and the proxy's reply header block decides the failure
  (`TftpMasqueReply`): `101` or `2xx` is exit 7 `bind() failed; Invalid arguments`, any
  other status exit 7 `CONNECT-UDP tunnel failed, response N` (0 for a first line that is
  not a status line), a close before the header block ends exit 56
  `Proxy CONNECT aborted`. The connect timeout, 300 s by default, passing before the reply ends is
  exit 28 `Proxy CONNECT aborted due to timeout` (BL-7546). `-v` shows curl 8.22.0's lines (`TftpMasqueEvents`, BL-6223): the
  ALPN line, `Establishing HTTP proxy UDP tunnel to host:port`, the request and reply heads,
  `CONNECT-UDP tunnel failed, response N` or, after a tunnel that opens, `CONNECT-UDP phase
  completed ...`, `Established connection ...`, `set timeouts for state 0 ...` and the bind
  failure, then `closing connection #N`. The connect target carries `ConnectFailureDestination`
  (the server's `host:port`), so a proxy that cannot be dialled fails as
  `Failed to connect to <server>:<port> over proxy <proxy host> ...`. All of it happens before the file name is checked (ADR-0056,
  rule 4; ADR-0096; measured by BL-330, BL-345 and BL-398). Without that connector the
  request is not sent and the result is exit 7 `bind() failed; Invalid arguments`.
- Through a SOCKS proxy (`Socks4`, `Socks4a`, `Socks5`, `Socks5Hostname`) nothing is sent,
  neither to the proxy nor to the server, and the file name is not checked. The proxy's
  name is resolved first: a channel to the proxy is opened over the optional
  `socksProxyConnector` (else the handler's own) and closed unused. A name that does not
  resolve ends with exit 5 `Could not resolve proxy: <name>` (ADR-1483, measured by
  BL-6103), any other failed open with the connector's code and message, and otherwise the
  transfer ends with exit 97 `Send failure: Socket is not connected` on Windows and `Send failure:
  Destination address required` elsewhere (ADR-0096; measured by BL-398 and BL-7546). Both failures report curl 8.22.0's `-v` lines (`NameNotResolved`,
  `SocksGreetingNotSent`) and a report marked `UsedProxy`; exit 97's also times the proxy's
  name lookup and the end (BL-6124). Before exit 97's lines the handler's
  `ReportSocksProxyResolve` writes the proxy's `Host <name>:<port> was resolved.`, `IPv6:`,
  `IPv4:` and `was found in DNS cache` lines; the engine sets it to the pool's
  `ReportResolveAsync` (BL-6136, ADR-1498).
- Diagnostic log (`--log-level`, ADR-0222, BL-927): `TftpTransferLog` writes under the
  `tftp` component - a download's read request and its options and the options an OACK
  agreed (`info`), each packet received (`verbose`), a retransmission and a `blksize` the
  server changed or ignored (`warning`), an ERROR packet's code and text (`error`) - and,
  for every transfer, its end: bytes and milliseconds at `info`, or its `CurlExitCode`
  at `error`.
- A host that does not resolve (exit 6) reports to `-v` the failure twice, `Could not
  resolve: <host>:<port>` and `closing connection #N`; a refused `.onion` name reports the
  refusal once, then `Could not resolve: <host>:<port>`, `Could not resolve: <host>` and
  the closing line (`NameNotResolved`, measured with curl 8.22.0, BL-6135). The lines name the
  destination the connector gives (a `--connect-to` mapping's). A failure a negative DNS cache
  entry answered (`DatagramOpenResult.IsNegativeDnsCacheEntry`; with the system resolver the
  third transfer to a host and port on, the second only repeating the first's lines) reports
  `Negative DNS entry`, the failure once, both `Could not resolve:` lines and the closing line,
  for a SOCKS proxy's name too (BL-6140, ADR-1505).
- `-v` and `--trace` (BL-933): `TftpTransferEvents` reports curl 8.21.0's lines to
  `ITransferContext.Events` once the channel opens - `  Trying <ip>:<port>...`,
  `Established connection to <host> (<ip> port <port>) from  port 0 `, `set timeouts for
  state 0|1|2; Total <ms left, 0 for none>, retry R maxtry M`, each OACK option as
  `got option=(n) value=(v)` with `blksize parsed from OACK (A) requested (R)` and, for a
  download only, `tsize parsed from OACK (N)`, `Connected for receive|transmit`, `Timeout
  waiting for block N ACK. Retries = R` for a re-send once the server has answered,
  `Received ACK for block N, expecting M` for an upload's ACK of the wrong block,
  `Received last DATA packet block N again.` and `Received unexpected DATA packet block
  N, expecting block M` (M wraps from 65535 to 0) for a download's repeated or
  out-of-order block (BL-1304), `TFTP error: <text>` for an ERROR packet whose text ends in a NUL, and `shutting down
  connection #0` - and each downloaded block's bytes as data received. An upload reports
  no data sent, as curl reports none.
