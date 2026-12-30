<#
.SYNOPSIS
    Records one real curl exchange against a canned loopback server, as test fixtures:
    the request bytes curl sent, its stdout, its stderr and its exit code.

.DESCRIPTION
    Expected bytes in Curl's HTTP tests come from real curl, measured first. This script
    is how they are measured. It binds 127.0.0.1:<Port> with
    System.Net.Sockets.TcpListener, runs curl with the given arguments, and for each of
    the first <Connections> connections curl opens it:

      1. reads the request until the header block ends (CRLF CRLF) and, when the
         headers carry Transfer-Encoding: chunked (checked first, even beside a
         Content-Length, as upstream's sws.c does: until the closing chunk) or
         Content-Length, until the body has
         arrived - each read waits at most one second (RequestReadMilliseconds), so a body that never comes
         ends the read instead of hanging it;
      2. records the raw request bytes;
      3. sends that connection's canned response and closes the connection.

    It then writes five files to OutDirectory:

      request.bin   the raw request bytes, every connection's in the order accepted
      reads.txt     HTTP mode only: one line per read the server made, "<connection> <bytes>",
                    which shows how curl split its writes (one TLS record a read with -Tls)
      stdout.bin    curl's standard output, byte for byte
      stderr.txt    curl's standard error, byte for byte
      exitcode.txt  curl's exit code, as decimal digits with no line ending
      timing.json   one UTF-8 JSON object: "executable" (the full path of the curl
                    run), "elapsedMilliseconds" (wall clock from start to exit),
                    "peakWorkingSetBytes" and "samples", so the same exchange can be
                    timed for real curl and for Curl

    The peak working set is sampled every 10 ms while curl runs, because it cannot be
    read after the process exits on every platform; the largest reading is kept. Very
    short runs can under-report it, and a run that ends before the first sample
    reports 0 bytes and 0 samples.

    A connection curl never opens is not waited for: once curl exits, the listener is
    stopped. The script exits 0 when the fixtures were written, whatever curl's own
    exit code was; recording a failing curl is as useful as recording a passing one.

.PARAMETER Port
    The loopback TCP port to listen on. The URL in CurlArgs must use the same port.

.PARAMETER Response
    The canned response, as a string with backslash escapes: \r \n \t \0 \\ \" \' and
    \xHH (two hex digits). After decoding, each character becomes one byte (Latin-1),
    so a character above U+00FF is an error. The response is sent exactly as given;
    the script adds nothing. Defaults to an empty 200 with Content-Length: 0.
    Give several, one per connection, to answer a followed redirect's hops
    differently: connection N gets the Nth, and every connection past the last gets
    the last.

.PARAMETER CurlArgs
    The arguments passed to curl, one per element. Each is quoted for the Windows
    command line as needed, so an argument with spaces or quotes reaches curl intact.
    powershell -File hands a comma-separated list to the script as one string, so under
    -File a single CurlArgs string is split at its commas back into the list (BL-528).
    To pass an argument that itself holds a comma, run the script from PowerShell
    (& or .\) instead. An empty element reaches curl as an empty argument (""), as
    when measuring how an option treats a blank value.

.PARAMETER OutDirectory
    Where the four fixture files are written. Created if missing; existing fixture
    files there are overwritten.

.PARAMETER Connections
    How many connections to serve. Default one per Response entry (1 for a single Response). Use more for a run that makes several
    requests, such as several URLs or a followed redirect.

.PARAMETER ResponseDelayMilliseconds
    How long to wait after reading each request before sending the response. Default 0.
    Use it to make a hop take a known time, as when measuring how -m counts across a
    followed redirect.

.PARAMETER ServeConcurrently
    Serve every connection curl opens at the same time, instead of one after another, as when
    a -Z run opens a second connection while the first still waits for its answer (BL-7642).
    Requests are answered with the Response entries in the order they arrive, over all
    connections (the last repeats), each request taken to end at its header block; connections
    stay open until curl closes them. request.bin holds the connections in the order curl
    opened them, and transcript.txt says which connection each request arrived on. HTTP mode
    over cleartext only.

.PARAMETER ConcurrentAnswerDelayMilliseconds
    With ServeConcurrently, how long after each request its answer is sent: one entry per
    request in arrival order, the last repeating. Default 0.

.PARAMETER Reset
    Instead of reading a request and answering it, reset each connection as soon as it
    is accepted: the socket closes with a zero linger time, so Windows sends a TCP RST
    rather than a FIN. Use it to measure what curl prints when the server resets the
    connection, as during a TLS handshake (BL-369). request.bin is then empty.

.PARAMETER ResetAfterResponse
    After sending each response (and after HoldOpenMilliseconds, when given), close the
    connection with a zero linger time, so Windows sends a TCP RST rather than a FIN and
    curl's next write fails with a connection reset at once. Use it to measure what curl
    prints when a write fails after the server has spoken, as for a telnet negotiation
    reply (BL-1312). Default off: close with a FIN.

.PARAMETER RefuseAfterConnection
    After serving this many connections, stop listening for RefuseMilliseconds and then
    listen again, so a connect curl makes meanwhile is refused, as for a --retry attempt
    that cannot connect (BL-7591). Listening stops before the last of those connections is
    answered, so curl's reconnect on reading that answer is refused too (BL-7641). HTTP mode
    only; give Port, and have curl connect again afterwards, or the script waits for a
    connection that never comes.

.PARAMETER RefuseMilliseconds
    How long RefuseAfterConnection stops listening. Default 6000.

.PARAMETER HalfCloseAfterResponse
    After sending each response, shut down the send side (a FIN) and go on reading, so
    with HoldOpenMilliseconds anything curl still sends on the connection is recorded. Use
    it to measure how curl finds a kept connection the server has closed (BL-2018).

.PARAMETER HoldOpenMilliseconds
    After sending each response, keep the connection open instead of closing it, until
    curl closes its end or this many milliseconds pass without a byte from curl, and
    record anything curl sends meanwhile. Default 0: close at once. Use it to measure
    what curl does with a response that stops without the peer closing, such as a head
    that never ends (BL-480). The script always reports how long curl ran.

.PARAMETER AnswerHeldRequests
    With HoldOpenMilliseconds, how many more requests arriving on a held connection are
    answered, each with the response after the one before it (the last repeats), so a
    later URL or -:/--next option group can reuse the connection (BL-754). Default 0:
    what arrives is only recorded.

.PARAMETER TlsRequestClientCertificate
    With -Tls in HTTP mode, ask curl for a client certificate in the TLS 1.2 handshake and accept any it sends, as for a
    server that refuses a request after a certificate request (BL-7638).

.PARAMETER ResetWithoutDraining
    With RespondAfterBodyBytes, reset the connection right after the response, leaving what curl still sends unread, so
    its next write fails with the response still waiting (BL-7638).

.PARAMETER RespondAfterBodyBytes
    Instead of reading the whole request, send the response as soon as the header block
    and this many body bytes have arrived, then go on reading (and recording) whatever
    curl still sends until it stops for two seconds or closes its end. Default -1: off.
    Each read then waits up to five seconds, so curl's one-second wait for
    100 Continue does not end the read early. Use it to measure a response that arrives
    while the body is being sent (BL-319, BL-395). With ResponseDelayMilliseconds over
    1000, RespondAfterBodyBytes 0 holds each answer until curl's one-second wait for
    100 Continue has expired, so curl has begun sending the body before the answer
    comes: a deterministic early answer to an Expect: 100-continue upload (BL-3827).
    With -Http2Origin, the HTTP/2 request is answered (as -ProxyStatus, -Http2Frames and
    the like say) once this many DATA bytes have arrived, from 1 up, instead of at its
    HEADERS, and no WINDOW_UPDATE is sent until then; 65535, the initial window, answers
    an upload curl has stopped to wait for window, so the DATA recorded after the answer
    shows whether curl goes on sending (BL-5973).
    With -Http2 as a proxy, the tunnel's Response (or its reset, Http2ResetCode) waits until this
    many bytes have come through the tunnel, the request's head included; WINDOW_UPDATEs are sent
    meanwhile, so an upload past the window can be measured (BL-7072).

.PARAMETER RequestReadMilliseconds
    How long each read of an HTTP request waits for its next byte before the request is
    taken as it stands and answered. Default 1000. Give more than 1000 to wait out curl's
    one-second wait for 100 Continue before it sends a body, so the response comes only
    once the whole request is in, as upstream's sws answers (the gap office's
    cross-check passes 3000). Ignored with RespondAfterBodyBytes, whose reads wait five
    seconds.

.PARAMETER StandardInput
    What curl reads from standard input, with the same backslash escapes as Response.
    It is written in full and then standard input is closed. Default empty: standard
    input is closed at once. Use it to measure an option that reads '-', such as
    -b - (BL-316).

.PARAMETER Ftp
    Serve one FTP session instead of HTTP responses: send a greeting, then read curl's
    commands one line at a time and answer each from a table of replies, opening a
    passive data connection for EPSV, PASV, RETR, LIST, STOR and APPE. request.bin then holds every
    command line curl sent on the control connection, and transcript.txt holds both
    directions, each line prefixed "> " (curl) or "< " (server). Response,
    Connections, ResponseDelayMilliseconds and Reset are ignored.

    The default replies are: greeting 220, USER 331, PASS 230, PWD 257 "/", EPSV 229
    with the data port, PASV 227 with 127.0.0.1 and the data port, TYPE 200, SIZE 213
    with FtpData's length, MDTM 213 20260927123456, CWD 250, REST 350 (remembering the
    offset), RETR 150 then FtpData from the last REST offset over the data connection
    then 226 (LIST and NLST the same), STOR 150 then every byte curl sends over the data
    connection until it closes it then 226 (APPE the same), QUIT 221 (and the session
    ends), and 502 for any other command. A data connection curl closes early (a range
    read) is not an error. The bytes received on STOR's and APPE's data connections are
    written to upload.bin, and each upload adds one "= <n> bytes received on the data
    connection: <bytes>" line to transcript.txt (BL-439).

    Active mode and TLS (BL-437): EPRT and PORT are answered 200 and remember the address
    curl announced, and every later data connection is then dialled to that address instead
    of accepted on the passive listener. AUTH is answered 234 and the control connection is
    then served over TLS with the same throwaway certificate as -Tls (curl needs -k), with a
    "= TLS handshake completed on the control connection" line in transcript.txt; an
    overridden AUTH whose reply starts 234 is upgraded the same way. PBSZ is answered 200,
    PROT 200, and after PROT P (or with -Tls, until a PROT C or a refused PROT) every data
    connection is TLS too, ended with close_notify when the server sends.

    CCC (BL-636) is answered 200, and the server then clears TLS from the control
    connection: it sends close_notify, reads curl's close_notify if that is what curl sends
    next, and reads the rest of the session in plain text, with a "= TLS cleared from the
    control connection" line in transcript.txt (or "= TLS cleared from the control
    connection without curl's close_notify" when curl went straight on in plain text, as
    --ftp-ssl-ccc-mode passive does, or hung up). An overridden CCC whose reply is below
    500 is cleared the same way, as curl clears it; a 5xx leaves the control connection
    in TLS.

.PARAMETER FtpReply
    Overrides for the FTP reply table, each 'VERB=reply' with the same backslash escapes
    as Response, e.g. 'PASS=430 Access denied'. The reply is sent as given with CRLF
    appended. VERB is a command name in capitals, GREETING for the greeting, or RETRDONE
    for the reply sent after RETR's or LIST's data, RETROPEN for the 150 sent before it
    (still opening the data connection, e.g. 'RETROPEN=150 Opening (5 bytes)', BL-3627), or STORDONE for the reply sent after
    STOR's or APPE's data. An overridden EPSV, PASV, RETR, LIST, NLST, STOR or APPE sends
    only the reply: no data connection is offered. The reply CLOSE closes the control
    connection instead of answering, e.g. 'PWD=CLOSE', and the reply STALL sends nothing and
    waits for curl's next command, e.g. 'USER=STALL' or 'GREETING=STALL' (BL-512). Several overrides for one VERB are
    answered in the order given, one per command, the last repeating for the rest, e.g.
    'CWD=550 No such directory' 'CWD=250 OK' (BL-436). In a reply, {DATAPORT} stands for
    the data listener's port and {DATAPORT_HI} and {DATAPORT_LO} for its two PASV numbers,
    e.g. 'PASV=227 Entering Passive Mode (127,0,0,2,{DATAPORT_HI},{DATAPORT_LO})'. A line
    {PAUSE} between reply lines sends the lines before it, waits a second and sends the
    rest, e.g. 'RETR=150 Opening\r\n{PAUSE}\r\n425 Cannot open data connection' (CGR-099).

.PARAMETER FtpProxyReply
    With -Ftp, the listener is also the HTTP proxy curl tunnels through (-p -x 127.0.0.1:<Port>):
    each entry, with the Response escapes, answers one CONNECT, in order. The control tunnel's
    CONNECTs are answered until a 2xx, then FTP is served inside it. After each EPSV or PASV
    reply curl's next connection is read as the data CONNECT: a 2xx makes it the data
    connection, anything else is answered and closed (BL-7557). transcript.txt holds every
    CONNECT head.

.PARAMETER FtpCccAwaitsCloseNotify
    In -Ftp mode, answer CCC by waiting for curls close_notify before sending the servers
    own, instead of sending the servers at once (BL-4910).

.PARAMETER FtpData
    The file served by RETR, and the listing served by LIST, in -Ftp mode, with the
    same backslash escapes as Response.
    Default empty.

.PARAMETER FtpDataHoldMilliseconds
    How long, in -Ftp mode, the server keeps a RETR, LIST or NLST data connection open after
    sending FtpData, before it closes it and sends the 226. Default 0. With a SIZE override
    larger than FtpData it stalls a download midway, to measure -m mid-RETR (BL-512).

.PARAMETER FtpDataKeepOpen
    In -Ftp mode, never shut down or close a RETR, LIST, NLST, STOR or APPE data connection:
    after the data (for STOR and APPE, once curl has ended its side) the server sends the 226
    and leaves the data connection open until the session ends, so under PROT P it never
    answers curl's TLS shutdown (BL-7253).

.PARAMETER FtpDataReset
    In -Ftp mode, end a RETR, LIST or NLST data connection with a TCP reset instead of a
    close, after FtpData and FtpDataHoldMilliseconds, to measure a reset after the last byte
    (BL-7052).

.PARAMETER FtpDialBeforeOpening
    In -Ftp mode after EPRT or PORT, dial curl's data connection before sending RETR's, LIST's
    or NLST's 150 rather than after it, as a server that connects first does (BL-7052).

.PARAMETER Smtp
    Serve one SMTP session instead of HTTP responses (BL-529): send a greeting, then read
    curl's command lines one at a time and answer each from a table of replies, as -Ftp
    does. request.bin then holds every line curl sent, the message body after DATA
    included, and transcript.txt holds both directions, each line prefixed "> " (curl)
    or "< " (server). Response, Connections, ResponseDelayMilliseconds and Reset are
    ignored. With -Tls it serves implicit TLS from the first byte, as smtps:// expects.

    The default replies (RFC 5321) are: greeting 220 localhost ESMTP; EHLO a multiline
    250 advertising AUTH PLAIN LOGIN CRAM-MD5, STARTTLS (left out once the session is
    TLS), SIZE 1000000, 8BITMIME and SMTPUTF8; HELO 250; AUTH 235, after the 334
    continuations the mechanism needs (PLAIN without an initial response one, LOGIN one
    per credential it still lacks, CRAM-MD5 one challenge, DIGEST-MD5 a fixed RFC 2831
    challenge for realm "localhost" and nonce "OA6MG9tEQGm2hh" and then an rspauth line
    that is not checked), each continuation line curl
    sends recorded like a command; MAIL 250; RCPT 250; DATA 354, then every line up to
    and including the lone "." that ends the body, then 250; VRFY 250; EXPN 250; HELP
    214; NOOP 250; RSET 250; QUIT 221 (and the session ends); and 502 for any other
    command. STARTTLS is answered 220 and the session is then served over TLS with the
    same throwaway certificate as -Tls (curl needs -k), with a "= TLS handshake completed
    on the control connection" line in transcript.txt.

.PARAMETER SmtpReply
    Overrides for the SMTP reply table, each 'VERB=reply' with the same backslash escapes
    as Response, e.g. 'RCPT=550 no such user'. The reply is sent as given with CRLF
    appended; a multiline reply is written with \r\n between its lines. VERB is a command
    name in capitals, GREETING for the greeting, or DATADONE for the reply sent after the
    message body. An overridden AUTH sends only the reply, with no continuations. An
    overridden DATA whose reply starts 354 still reads the body, and an overridden
    STARTTLS whose reply starts 220 still switches to TLS. The reply CLOSE and the use of
    several overrides for one VERB work as in FtpReply.

.PARAMETER SmtpIdleMilliseconds
    How long, in -Smtp mode, the server waits for curl's next line before it hangs up.
    Default 5000.

.PARAMETER Imap
    Serve one IMAP4rev1 session instead of HTTP responses (BL-531): send an untagged
    greeting, then read curl's tagged commands one at a time and answer each with its
    untagged data and a tagged completion that echoes curl's tag (A001 OK ...), from a
    table of replies. A command line ending in a literal {n} is answered "+ Ready for
    literal data" (nothing for a non-synchronizing {n+}) and its n bytes and the rest of
    the command are read before the reply, so an APPEND upload is recorded whole.
    request.bin then holds every byte curl sent, literals included, and transcript.txt
    holds both directions, each line prefixed "> " (curl) or "< " (server). Response,
    Connections, ResponseDelayMilliseconds and Reset are ignored. With -Tls it serves
    implicit TLS from the first byte, as imaps:// expects.

    The default replies (RFC 3501) are: greeting
    * OK [CAPABILITY IMAP4rev1 STARTTLS AUTH=PLAIN AUTH=LOGIN] ready; CAPABILITY the same
    list (STARTTLS left out once the session is TLS); LOGIN OK; AUTHENTICATE OK, after
    the "+" continuations the mechanism needs (PLAIN without an initial response one,
    LOGIN one per credential it still lacks), each continuation line curl sends recorded
    like a command; SELECT and EXAMINE FLAGS, * 2 EXISTS, * 0 RECENT,
    * OK [UIDVALIDITY 1] and * OK [UIDNEXT 3], then OK [READ-WRITE] or [READ-ONLY];
    FETCH and UID FETCH * <n> FETCH (<item> {length}) carrying ImapMessage as a literal,
    for the first message number curl named and echoing the item it asked for; LIST two
    mailboxes, INBOX and Sent; SEARCH and UID SEARCH * SEARCH 1 2; APPEND OK once its
    literal has arrived; NOOP OK; LOGOUT * BYE then OK (and the session ends); and BAD
    for any other command. STARTTLS is answered OK and the session is then served over
    TLS with the same throwaway certificate as -Tls (curl needs -k), with a
    "= TLS handshake completed on the control connection" line in transcript.txt.

.PARAMETER ImapReply
    Overrides for the IMAP reply table, each 'COMMAND=reply' with the same backslash
    escapes as Response, e.g. 'LOGIN=NO denied'. COMMAND is the command name in capitals,
    'UID FETCH' or 'UID SEARCH' for a UID command, or GREETING for the greeting. The reply
    is written without the tag: its last line is sent with curl's tag in front and any
    lines before it, separated by \r\n, are sent as given, so
    'SELECT=* 0 EXISTS\r\nOK [READ-WRITE] done' serves an empty mailbox. The greeting is
    sent exactly as given. An overridden AUTHENTICATE sends only the reply, with no
    continuations; an overridden STARTTLS whose last line starts OK still switches to
    TLS; a literal is always read after its "+" continuation, whatever the reply. The
    reply CLOSE and the use of several overrides for one COMMAND work as in FtpReply.

.PARAMETER ImapMessage
    The message FETCH and UID FETCH serve as a literal in -Imap mode, with the same
    backslash escapes as Response. Default a four-line message ending in CRLF:
    From: sender@example.com, To: recipient@example.com, Subject: Recorded, a blank line
    and "Hello from the recorder.".

.PARAMETER ImapIdleMilliseconds
    How long, in -Imap mode, the server waits for curl's next line before it hangs up.
    Default 5000.

.PARAMETER Pop3
    Serve one POP3 session instead of HTTP responses (BL-530): send a greeting, then read
    curl's command lines one at a time and answer each from a table of replies, as -Smtp
    does. A multi-line reply ends with a lone "." line and every line of it that starts
    with "." is dot-stuffed (RFC 1939 3). request.bin then holds every line curl sent and
    transcript.txt holds both directions, each line prefixed "> " (curl) or "< " (server),
    multi-line replies as sent, stuffing included. Response, Connections,
    ResponseDelayMilliseconds and Reset are ignored. With -Tls it serves implicit TLS from
    the first byte, as pop3s:// expects.

    The default replies (RFC 1939, RFC 2449, RFC 5034) are: greeting
    +OK POP3 ready <1896.697170952@localhost>, the timestamp APOP digests; CAPA a
    multi-line list of USER, SASL PLAIN LOGIN, STLS (left out once the session is TLS),
    TOP and UIDL; USER +OK; PASS +OK; APOP +OK; AUTH +OK, after the "+" continuations the
    mechanism needs (PLAIN without an initial response one, LOGIN one per credential it
    still lacks), each continuation line curl sends recorded like a command, and AUTH
    without a mechanism a multi-line list of PLAIN and LOGIN; a maildrop of two copies of
    Pop3Message, so STAT +OK 2 <both sizes>, LIST a multi-line listing of both and
    LIST n the one line +OK n <size>; RETR n Pop3Message multi-line; TOP n k its headers,
    the blank line and its first k body lines, multi-line; UIDL a multi-line listing of
    uid-1 and uid-2 and UIDL n one line; DELE +OK; RSET +OK; NOOP +OK; QUIT +OK (and the
    session ends); and -ERR for any other command. STLS is answered +OK and the session is
    then served over TLS with the same throwaway certificate as -Tls (curl needs -k), with
    a "= TLS handshake completed on the control connection" line in transcript.txt.

.PARAMETER Pop3Reply
    Overrides for the POP3 reply table, each 'VERB=reply' with the same backslash escapes
    as Response, e.g. 'PASS=-ERR denied'. VERB is a command name in capitals or GREETING
    for the greeting. The reply is sent exactly as given with CRLF appended, so a
    multi-line reply is written with \r\n between its lines and ends in its own "."
    line, e.g. 'LIST=+OK\r\n.' for an empty maildrop. An overridden AUTH sends only the
    reply, with no continuations, and an overridden STLS whose reply starts +OK still
    switches to TLS. The reply CLOSE and the use of several overrides for one VERB work
    as in FtpReply.

.PARAMETER Pop3Message
    The message RETR and TOP serve, and whose length LIST and STAT report, in -Pop3 mode,
    with the same backslash escapes as Response. It is dot-stuffed as it is sent. Default
    a six-line message ending in CRLF: From: sender@example.com, To:
    recipient@example.com, Subject: Recorded, a blank line, "Hello from the recorder."
    and ".A line that starts with a dot.", which exercises the stuffing.

.PARAMETER Pop3IdleMilliseconds
    How long, in -Pop3 mode, the server waits for curl's next line before it hangs up.
    Default 5000.

.PARAMETER Tftp
    Serve one TFTP transfer on UDP instead of HTTP responses (BL-932): bind UDP on
    ListenAddress and Port, take curl's first request there, and answer it from a fresh
    ephemeral port, as RFC 1350 requires. A read request (RRQ) is answered with TftpData
    in DATA blocks of the agreed block size, each sent once the previous one is
    acknowledged; a write request (WRQ) is answered with ACK 0 and every DATA block curl
    sends is acknowledged, its bytes written to upload.bin. When the request carries
    blksize, tsize or timeout (RFC 2347, 2348, 2349), the first answer is an OACK echoing
    them - tsize filled in with TftpData's length for an RRQ - unless -TftpNoOack is given,
    and the transfer then uses the requested block size. A repeated ACK (or DATA) is
    answered by sending the last packet again, and a repeated request by sending the first
    answer again, so curl's retransmissions are served. The transfer ends when the last
    block is acknowledged, when curl sends an ERROR, or after TftpIdleMilliseconds without
    a datagram.

    datagrams.txt then holds one line per datagram in both directions, in order: "> " for
    curl's, "< " for the server's, the bytes as lowercase hex, a space and a decoded
    summary, e.g. "> 000166696c65006f6374657400... RRQ file octet blksize=512 tsize=0",
    "< 00030001... DATA 1 6 bytes", "> 00040001 ACK 1", "< 0005... ERROR 1 File not found"
    or "< 0006... OACK tsize=6". There is no request.bin. Combining it with -Ftp, -Smtp,
    -Imap, -Pop3, -Script, -Tls, -NoServer, -UnixSocket or -UdpSink is refused.

.PARAMETER TftpData
    The file an RRQ is answered with, in -Tftp mode, with the same backslash escapes as
    Response. Default 'hello\n'.

.PARAMETER TftpReply
    Overrides for the -Tftp transfer, each 'STEP=reply'. 'RRQ=ERROR <code> <text>' (or
    WRQ) answers the request with an ERROR packet of that code and text instead of a
    transfer, e.g. 'RRQ=ERROR 1 File not found'. '<packet><n>=DROP', where packet is ACK
    or DATA, drops the n-th packet of that kind once, whichever side sends it: one curl
    sends is ignored the first time it arrives, one the server sends is not sent the first
    time, so curl times out and retransmits. E.g. 'ACK1=DROP' on a download ignores curl's
    ACK 1, and 'DATA1=DROP' does not send block 1 until curl asks again. '<step>=PACKET <hex>'
    sends the raw datagram given in hex once, just before the server's own answer to that
    step, where the step is RRQ, WRQ, or the ACK or DATA curl sends: e.g. 'RRQ=PACKET
    00040000' answers a read request with ACK 0 before its first DATA or OACK, and
    'DATA1=PACKET 0009' sends opcode 9 before acknowledging an upload's block 1.

.PARAMETER TftpNoOack
    In -Tftp mode, ignore the options a request carries: answer with no OACK and transfer
    in RFC 1350's 512-byte blocks.

.PARAMETER TftpIdleMilliseconds
    How long, in -Tftp mode, the server waits for curl's next datagram before it ends the
    transfer. Default 15000, longer than curl's retransmission interval.

.PARAMETER Script
    Serve one connection from a script of steps instead of HTTP responses, for binary
    request-reply protocols that no line-at-a-time mode speaks, such as LDAP's BER
    messages or SMB's frames (BL-532). The value is the path of a text file with one step
    per line, run in order; blank lines and lines starting with # are skipped:

      read        wait up to ScriptIdleMilliseconds for curl's first byte, then keep
                  reading until curl is silent for ScriptGapMilliseconds
      read <N>    read until N bytes have arrived
      read ber    read one whole BER element (X.690 8.1), such as one LDAP message,
                  from its identifier and definite length octets
      send <b>    send the bytes <b>, with the same backslash escapes as Response
      pause <N>   wait N milliseconds before the next step, so a reply can be split
                  across segments with a gap between them (BL-1434)
      tls         handshake TLS 1.2 on the connection with the -Tls throwaway
                  certificate and run the later steps inside it, as a proxy does after
                  accepting a CONNECT for ldaps:// (BL-6091); a failed handshake ends
                  the session. The read before it must be a counted one (read <N>):
                  a bare read leaves a read waiting on the plain connection, which would
                  take the first TLS bytes, so the step refuses to run after one
      tls h2      as tls, offering h2 by ALPN, so curl speaks HTTP/2 over it (BL-7595). Each send
                  is then one TLS record
      shutdown    send TLS close_notify after a tls step, then close and end the session
      close       close the connection and end the session
      reset       reset the connection (RST, not FIN) and end the session, so curl's
                  next receive or send fails with an I/O error (BL-845)

    A read takes only the bytes it asked for; any curl sent beyond them wait for the next
    read. A read that gets no byte for ScriptIdleMilliseconds, or during which curl closes
    its end, ends the session with a line saying so in transcript.txt, instead of
    hanging. When the steps run out, the connection is closed. When the first step is a
    read, every connection curl opens is accepted and the session is served on the first
    one curl writes to: the Windows build's WinLDAP opens a connection of its own beside
    the one curl opened, and speaks only on its own. The others are closed when the
    session ends, and transcript.txt notes how many there were. Once the session ends the
    listener stops, so a connection curl opens afterwards is refused at once. request.bin then holds
    every byte curl sent, and transcript.txt one line per step: "> " and the bytes a read
    took, or "< " and the bytes sent, as lowercase hex pairs separated by spaces, and "= "
    lines for how the session ended. Response, Connections, ResponseDelayMilliseconds and
    Reset are ignored. With -Tls it serves TLS from the first byte, as ldaps:// expects:
    when the first step is a read, it handshakes every connection that sends bytes, reads
    each inside TLS, and serves the session on the first to send bytes there, so a
    connection curl handshakes and closes unused is skipped and WinLDAP's own second ldaps
    connection is answered (BL-4044); transcript.txt notes each handshake.

    For example, this script answers curl's LDAP simple bind with success and records
    the search request that follows it:

      # BindRequest from curl
      read ber
      # BindResponse, message ID 1, resultCode success (RFC 4511 4.2.2)
      send \x30\x0c\x02\x01\x01\x61\x07\x0a\x01\x00\x04\x00\x04\x00
      # SearchRequest from curl
      read ber
      close

.PARAMETER ScriptIdleMilliseconds
    How long, in -Script mode, a read waits for a byte from curl before it ends the
    session. Default 5000.

.PARAMETER ScriptGapMilliseconds
    How long, in -Script mode, a bare read waits for more bytes after the last that
    arrived before it takes what it has. Default 250.

.PARAMETER Tls
    Answer each connection over TLS 1.2 instead of plain TCP, so the recorder can stand
    in for an HTTPS server or an HTTPS proxy (BL-398, BL-442). The certificate served
    is a throwaway self-signed RSA 2048 certificate for CN=127.0.0.1 (subject
    alternative name IP 127.0.0.1), made for this run and valid for one day; curl needs
    -k (or --proxy-insecure for a proxy) to accept it. request.bin, and the Response
    matching, hold the decrypted bytes, not the TLS records. The certificate is never
    added to a certificate store, and its key container is deleted when the run ends.
    A connection whose handshake fails is recorded as empty. -Reset resets the connection
    before any handshake. With -Ftp it serves implicit FTPS: the control connection is TLS
    from its first byte, as ftps:// expects (BL-437); with -Smtp, implicit SMTPS, as
    smtps:// expects (BL-529); with -Imap, implicit IMAPS, as imaps:// expects (BL-531);
    with -Pop3, implicit POP3S, as pop3s:// expects (BL-530); with -Script, TLS from the
    first byte, as ldaps:// expects (BL-532).

.PARAMETER TlsCloseNotify
    With -Tls, send TLS close_notify after each response before closing the connection.
    Without it the connection closes with no close_notify, a bare end of the transport
    (BL-819). HTTP mode only.

.PARAMETER TlsRootCertificateFile
    With -Tls, serve a certificate issued by a throwaway private root CA in place of the
    self-signed one, and write that root's PEM to this path so curl can be given
    --cacert <path> (BL-490); the root may sign certificates and CRLs. Neither certificate
    names a revocation endpoint, so the Schannel build's revocation check of the leaf ends
    "status unknown", as ADR-0321 describes. The root's key is never written; the file is left for the caller to delete.

.PARAMETER TlsCorruptSignature
    With -TlsRootCertificateFile, flip the last bit of the served certificate's signature, so the
    chain fails on its signature alone (BL-5066).

.PARAMETER TlsEmptyCrlFile
    With -TlsRootCertificateFile, also write a PEM "X509 CRL" signed by the throwaway root
    that revokes nothing, so curl can be given --crlfile <path> (BL-609). It is a version 1
    list (no extensions), valid from five minutes ago for one day. Left for the caller to
    delete.

.PARAMETER TlsRevokingCrlFile
    With -TlsRootCertificateFile, also write a PEM "X509 CRL" signed by the throwaway root
    that revokes the served certificate by its serial number, otherwise as TlsEmptyCrlFile
    (BL-609). Left for the caller to delete.

.PARAMETER TlsPublicKeyFile
    With -Tls, write the served certificate's public key (its SubjectPublicKeyInfo) to this
    path as a PEM "PUBLIC KEY" block, and the same key as DER to this path with ".der"
    appended, before curl runs, so curl can be given --pinnedpubkey <path> (BL-608). With
    -Tls, whether or not this is given, every "{TlsPublicKeySha256}" in CurlArgs is replaced
    by the base64 SHA-256 of that SubjectPublicKeyInfo, the hash --pinnedpubkey sha256//
    names. The files are left for the caller to delete.

.PARAMETER Http2
    With -Tls, stand in for an HTTPS proxy that picks h2 by ALPN (BL-1413, ADR-0408), so
    curl's --proxy-http2 tunnel can be measured. It serves one connection: TLS 1.2 with the
    throwaway certificate, the protocol ProxyAlpn names chosen by ALPN, then HTTP/2 framing -
    the connection preface, an empty SETTINGS, SETTINGS and PING acknowledged, and curl's
    HEADERS (and CONTINUATION) decoded with HPACK, Huffman strings included. The first
    request is answered with a HEADERS frame holding ":status: <ProxyStatus>" as an HPACK
    literal without indexing. A 2xx answer to a CONNECT opens the tunnel: once the DATA curl
    sends through it holds a blank line, the first Response is sent back as one DATA frame
    that ends the stream. Any other status, or a request that is not a CONNECT (curl
    forwards a plain http:// URL as a GET unless given -p), is answered with
    "content-length: 0" and ends the stream. The session ends when curl sends GOAWAY, hangs
    up, or is silent for five seconds.

    request.bin then holds the decrypted bytes curl sent (the preface and every frame), and
    transcript.txt one line per frame: "> " for curl's, "< " for the recorder's, e.g.
    "> HEADERS stream 1 flags 0x04" followed by ">   :method: CONNECT" and one such line per
    decoded header field, "> SETTINGS 3=100 4=10485760 2=0" or "> DATA stream 1 flags 0x00
    76 bytes: GET / HTTP/1.1\r\n...". With ProxyAlpn http/1.1 the lines are curl's CONNECT
    request and the tunnelled request, and the replies. Needs -Tls; combining it with -Ftp,
    -Smtp, -Imap, -Pop3, -Script, -NoServer, -UnixSocket or -Tftp is refused. Needs
    PowerShell 7 (pwsh), since Windows PowerShell 5.1's .NET Framework cannot choose a
    protocol by ALPN as a TLS server; HPACK's Huffman strings are decoded by .NET's own
    internal decoder, found by reflection.

.PARAMETER Http2Origin
    Stand in for an HTTP/2 origin server (BL-3209) instead of an HTTPS proxy; it implies
    -Http2 and uses the same frame logging. One connection, then the answer is the first
    Response over HTTP/1.1, or for HTTP/2 a HEADERS frame ":status: 200" with
    "content-length: 0" that ends the stream (a body-less answer; ProxyStatus picks the status).
      h2c-upgrade          plain TCP. A request with "Upgrade: h2c" is answered 101, then the
                           connection preface and frames, the request being stream 1. Any
                           other request is answered as HTTP/1.1.
      h2c-upgrade-ignored  plain TCP. The upgrade request is answered as ordinary HTTP/1.1
                           (the first Response), the upgrade ignored.
      prior-knowledge      plain TCP. A connection opening with the HTTP/2 preface ("PRI ")
                           is served HTTP/2; an HTTP/1.1 request is answered as HTTP/1.1.
      alpn                 needs -Tls. ProxyAlpn (h2 or http/1.1) is the one protocol offered
                           by ALPN; h2 gets HTTP/2 frames, http/1.1 gets the first Response.
    request.bin holds every byte curl sent; transcript.txt one line per frame or header line,
    as for -Http2. Needs PowerShell 7 (pwsh).
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http2Origin h2c-upgrade -Port 18080 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello' -Curl <nghttp2 curl> -CurlArgs '--http2','-sS','-w','%{http_version}','http://127.0.0.1:18080/' -OutDirectory fixtures\h2-origin-upgrade

.PARAMETER ProxyStatus
    With -Http2, the status the proxy answers curl's first request with: a 2xx opens a
    CONNECT tunnel, anything else refuses it. Default 200. With ProxyAlpn http/1.1 the
    status line's reason phrase is "Connection established" for 200, "Proxy Authentication
    Required" for 407, and "Status" otherwise.

.PARAMETER Http2ResetCode
    With -Http2Origin, answer every HTTP/2 request with RST_STREAM carrying this error code
    instead of a HEADERS frame, and serve every connection curl opens rather than one, so a
    retry on a new connection is recorded too (BL-3561: 13, HTTP_1_1_REQUIRED, makes curl
    resend over HTTP/1.1, which gets the first Response). Default -1, no reset.
    With -Http2 and RespondAfterBodyBytes, the CONNECT is answered with ProxyStatus and its
    tunnel is reset with this code once that many bytes have come through it (BL-7072).
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2ResetCode 13 -Port 18080 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 9\r\n\r\nh1 hello\n' -Curl <nghttp2 curl> -CurlArgs '--http2-prior-knowledge','-sS','http://127.0.0.1:18080/x' -OutDirectory fixtures\h2-reset-13

.PARAMETER Http2Answer
    With -Http2Origin, how every HTTP/2 request is answered instead of a plain :status plus
    content-length 0 (BL-3912): `push` sends a PUSH_PROMISE (END_HEADERS, promised stream 2,
    a GET / request header block) on the request's stream before the HEADERS `:status: 200`;
    `status:<value>` answers with that exact string as `:status` (`status:2x0`,
    `status:20`, `status:200 ` with a trailing space); `nostatus` answers with a HEADERS
    block holding only content-length 0. Default empty, the ordinary answer.
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2Answer push -Port 18080 -Response 'HTTP/1.1 200 OK\r\n\r\n' -Curl <nghttp2 curl> -CurlArgs '--http2-prior-knowledge','-sS','-i','http://127.0.0.1:18080/x' -OutDirectory fixtures\h2-push

.PARAMETER Http2NoSettings
    With -Http2 or -Http2Origin, never send the server's SETTINGS frame: the first frame curl
    gets is the answer's HEADERS (BL-3668, CGR-139: curl answers GOAWAY "SETTINGS expected"
    and exits 16). A GOAWAY's debug data is noted after its error code.
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2NoSettings -Port 18080 -Response 'HTTP/1.1 200 OK\r\n\r\n' -Curl <nghttp2 curl> -CurlArgs '--http2-prior-knowledge','-sS','-i','http://127.0.0.1:18080/x' -OutDirectory fixtures\h2-no-settings
.PARAMETER Http2HeaderField
    With -Http2Origin, more response header fields, each "name: value", sent in order after
    :status in the HEADERS frame as literals without indexing (BL-3665: transfer-encoding).
    Default none.
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2HeaderField 'transfer-encoding: chunked' -Port 18080 -Response 'HTTP/1.1 200 OK\r\n\r\n' -Curl <nghttp2 curl> -CurlArgs '--http2-prior-knowledge','-sS','-i','http://127.0.0.1:18080/x' -OutDirectory fixtures\h2-resp-te

.PARAMETER Http2Frames
    With -Http2Origin, answer the request with these frames instead of the HEADERS frame
    -ProxyStatus gives, so a malformed response can be measured (BL-3664). Each entry is one
    frame: 'H' for HEADERS or 'D' for DATA, then '!' when it ends the stream, a blank, and the
    content. 'B' and hex digits sends those bytes as they are, for any other frame or a cut one
    (BL-7048), and 'C -' closes the server's side of the connection, and the server goes on reading. A HEADERS frame's content is fields separated by '|', each 'name: value', sent
    as literals with a new name exactly as written (so upper case reaches curl); a DATA
    frame's content is text, with \r and \n as CR and LF.
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http2Origin prior-knowledge -Http2Frames 'H :status: 200|X-Upper: v','D! hello h2\n' -Port 18080 -Response 'HTTP/1.1 200 OK\r\n\r\n' -Curl <nghttp2 curl> -CurlArgs '--http2-prior-knowledge','-sS','-i','http://127.0.0.1:18080/x' -OutDirectory fixtures\h2-upper

.PARAMETER Http3StalledOrigin
    Serve HTTP/3 on UDP ListenAddress and Port over System.Net.Quic (msquic) with the
    throwaway certificate of -Tls, so curl needs -k and an HTTP/3 build (BL-5978). Every
    request is answered with a HEADERS frame holding the status of the first Response's
    status line (200 when it has none) and, when that Response has a body (at most 16383
    bytes), one DATA frame carrying it. Its stream is never ended, so -m ends the transfer,
    unless -Http3EndStream is given. transcript.txt holds one line per QUIC event with the milliseconds since the
    server was made: connections accepted, streams opened, bytes received (their count and
    the first 64 in hex, so the client's QPACK decoder stream shows), FINs, the client's
    stop-sendings ("writes closed by the client"), its stream resets ("read ended") and the
    end of the connection, the last three with System.Net.Quic's error name and, where
    there is one, the application error code. request.bin holds the request streams' bytes.
    Needs pwsh; refused with every other server mode.
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http3StalledOrigin -Port 18443 -Response 'HTTP/1.1 200 OK\r\n\r\nhello' -Curl <HTTP/3 curl> -CurlArgs '--http3-only','-k','-v','-m','2','https://127.0.0.1:18443/x' -OutDirectory fixtures\h3-stall

.PARAMETER Http3EndStream
    With -Http3StalledOrigin, end each answered stream (FIN) together with the answer, so
    the origin does not stall, to measure how curl treats a response that is complete
    (BL-5983: -f failing a 500).

.PARAMETER Http3ResetCode
    With -Http3StalledOrigin, reset the first request stream the origin answers (RESET_STREAM
    with this application error code, such as 0x102 for H3_INTERNAL_ERROR) 500 ms after its
    answer, so the head and any body have arrived; that answer never ends its stream. Later
    requests are answered as without it, so -Http3EndStream lets a second URL finish. The
    default, -1, resets nothing (BL-5997).
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http3StalledOrigin -Http3EndStream -Http3ResetCode 0x102 -Port 18443 -Response 'HTTP/1.1 200 OK\r\n\r\nhello' -Curl <HTTP/3 curl> -CurlArgs '--http3-only','-k','-v','-m','5','https://127.0.0.1:18443/x','https://127.0.0.1:18443/y' -OutDirectory fixtures\h3-reset

.PARAMETER Http3ResetBeforeAnswer
    With -Http3ResetCode, send the first request stream no answer at all: reset it as soon
    as its request arrives.

.PARAMETER Http3Frames
    With -Http3StalledOrigin, answer each request with these frames instead of the HEADERS and
    DATA the first Response gives, so a misordered response can be measured (BL-7014). Each
    entry is one frame, as for -Http2Frames without the '!': 'H' for HEADERS, its fields
    separated by '|', each 'name: value', or 'D' for DATA, a blank, then the content, with \r
    and \n as CR and LF; an entry '-' is no frame at all, so '-' alone answers with nothing (BL-7049). -Http3EndStream
    ends the stream after the last one.
    Example: pwsh -File .\Record-CurlExchange.ps1 -Http3StalledOrigin -Http3EndStream -Http3Frames 'H :status: 200','D ok\n','H x-t: 1','D more' -Port 18443 -Response 'HTTP/1.1 200 OK\r\n\r\n' -Curl <HTTP/3 curl> -CurlArgs '--http3-only','-k','-sS','https://127.0.0.1:18443/x' -OutDirectory fixtures\h3-frames

.PARAMETER ProxyAlpn
    With -Http2, the one protocol the proxy accepts by ALPN: h2 (the default) or http/1.1,
    to measure curl falling back to an HTTP/1.1 CONNECT when the proxy will not speak
    HTTP/2.

.PARAMETER FtpIdleMilliseconds
    How long, in -Ftp mode, the server waits for curl's next command before it hangs up.
    Default 5000. Raise it to measure a wait longer than five seconds, such as curl's
    60-second accept timeout when an active-mode data connection never arrives (BL-437).

.PARAMETER Curl
    The curl executable to run. Defaults to the reference build ADR-0009 and ADR-0018
    name, curl from Git for Windows' ucrt64 directory (Git 2.56.0 on, curl 8.22.0) or mingw64 directory (before it), found beside git.exe.

.PARAMETER ListenAddress
    The address the server (and, with -Ftp, its passive data listener, named in PASV's
    227 reply) binds. Default 127.0.0.1. Give the Windows host's address on the WSL
    network, with -Curl wsl.exe and CurlArgs '-d','Ubuntu','--','curl',..., to measure
    the Linux (OpenSSL) build of curl, which cannot reach Windows' loopback (BL-474).

.PARAMETER NoServer
    Bind no port and serve nothing: run curl against a server the caller started, such
    as a local OpenSSH sshd, an LDAP server or an SMB share, which a PowerShell loopback
    server cannot speak (BL-528). Only stdout.bin, stderr.txt, exitcode.txt and timing.json
    are written; there is no request.bin, since the script sees none of the traffic. Port,
    Response, Connections, ResponseDelayMilliseconds, Reset, HoldOpenMilliseconds,
    RespondAfterBodyBytes, FtpReply, FtpData, FtpIdleMilliseconds, SmtpReply,
    SmtpIdleMilliseconds, ImapReply, ImapMessage, ImapIdleMilliseconds, Pop3Reply,
    Pop3Message, Pop3IdleMilliseconds, ScriptIdleMilliseconds, ScriptGapMilliseconds and
    ListenAddress are ignored, and Port need not be given.
    Combining it with a server mode, -Ftp, -Smtp, -Imap, -Pop3, -Script or -Tls, is refused. StandardInput and Curl work as in every other mode.

.PARAMETER UdpSink
    Also bind UDP on ListenAddress and Port, and take every datagram curl sends there
    without ever answering, so a QUIC attempt (--http3, --http3-only) meets a silent
    peer rather than an ICMP port unreachable (BL-718). After curl exits, datagrams.txt
    holds one line per datagram in the order received, its bytes as lowercase hex. A
    client's first QUIC Initial can be decrypted from it offline (RFC 9001 section 5.2),
    which is how curl's transport parameters are read. Works in every mode, -NoServer
    included; Port must then be given.

.PARAMETER DnsPort
    Also run a DNS responder (BL-694) on ListenAddress, UDP and TCP, on each of these ports,
    for measuring curl's c-ares resolver with --dns-servers. Each query is answered with
    the query's ID and question, flags 0x8180 (a response, RD and RA set, NOERROR), and one
    answer record per DnsAnswerAddress of the asked family (A or AAAA; any other type gets
    none), TTL 60. After curl exits, dns.txt holds one line per query, in the order
    received: the milliseconds since the responder started (just before curl), the transport (udp or tcp), the port it
    arrived on, and the query bytes as lowercase hex (a TCP query without its two-byte
    length prefix). Works in every mode, -NoServer included.

.PARAMETER DnsSilentPort
    DnsPort ports that record each UDP query and never answer, so a server that does not
    reply can be measured beside one that does (BL-694). Give each port in DnsPort too.

.PARAMETER DnsAnswerAddress
    The addresses the DNS responder answers with. Default 127.0.0.1.

.PARAMETER DnsTruncate
    Answer every UDP query with the TC (truncated) flag set and no answer records, so the
    resolver has to ask again over TCP, which is answered in full (BL-694).

.PARAMETER DnsResponseCode
    The RCODE every DNS answer carries, e.g. 3 (NXDOMAIN) or 2 (SERVFAIL); any value but 0
    sends no answer records. Default 0 (NOERROR).

.PARAMETER DohPort
    Also serve DNS over HTTPS, HTTP/1.1 over TLS 1.2, on ListenAddress on each of these ports
    (BL-1173), for measuring curl's --doh-url. A release curl refuses an http:// DoH URL
    ("Protocol "http" is disabled"), so the server presents the same throwaway certificate
    as -Tls, and curl needs --doh-insecure (or --cacert with TlsRootCertificateFile). A POST body (application/dns-message) or a GET's dns= parameter (base64url) is answered
    by the same responder as DnsPort, with 200 and Content-Type application/dns-message,
    and logged in dns.txt with the transport doh. Works in every mode, -NoServer included.

.PARAMETER DohStatus
    The HTTP status every DohPort response carries, e.g. 503. Default 200.

.PARAMETER DohBody
    Text every DohPort response carries as its body in place of the DNS answer, e.g. junk, to
    measure an answer that does not decode. Default empty: the responder's DNS answer.

.PARAMETER DohAaaaResponseCode
    The RCODE a DohPort answer to an AAAA query carries in place of DnsResponseCode, to measure
    two address queries that are answered differently. Default -1: DnsResponseCode.

.PARAMETER DnsEchConfigList
    Answer HTTPS (type 65) queries with one ServiceMode record, priority 1, target ".",
    whose only parameter is ech (key 5) holding this base64 ECHConfigList (BL-1173). Without
    it an HTTPS query gets no answer record.

.PARAMETER UnixSocket
    Listen on a Unix domain socket at this path instead of TCP, for --unix-socket (BL-507).
    Any file already at the path is deleted first, and the socket file is deleted at the
    end. Only the HTTP mode serves over it: combining it with -Ftp, -Smtp, -Imap, -Pop3, -Script,
    -Tls, -NoServer or -UdpSink is refused. Port need not be given. Windows PowerShell 5.1
    runs on .NET Framework, which has no UnixDomainSocketEndPoint, so the socket is bound
    through a small C# EndPoint compiled with Add-Type; Windows 10 1803 or later has AF_UNIX.

.EXAMPLE
    .\Record-CurlExchange.ps1 -Port 18081 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello' -CurlArgs 'http://127.0.0.1:18081/a?b' -OutDirectory fixtures\default-get

    request.bin then holds
    GET /a?b HTTP/1.1\r\nHost: 127.0.0.1:18081\r\nUser-Agent: curl/8.24.0\r\nAccept: */*\r\n\r\n
    and stdout.bin holds hello.

.EXAMPLE
    .\Record-CurlExchange.ps1 -NoServer -CurlArgs '-sS','-k','sftp://tester:secret@127.0.0.1:2222/home/tester/a.txt' -OutDirectory fixtures\sftp-get

    Runs curl against an sshd the caller already started on port 2222 and records only
    what curl printed and its exit code.

.EXAMPLE
    .\Record-CurlExchange.ps1 -Port 18025 -Smtp -SmtpReply 'RCPT=550 no such user' -CurlArgs '-sS','--mail-from','a@b','--mail-rcpt','c@d','-T','mail.txt','smtp://127.0.0.1:18025/' -OutDirectory fixtures\smtp-rcpt-refused

    Serves one SMTP session that refuses the recipient; transcript.txt shows EHLO,
    MAIL FROM, RCPT TO and the 550, and request.bin the lines curl sent.

.EXAMPLE
    .\Record-CurlExchange.ps1 -Port 18143 -Imap -CurlArgs '-sS','-u','u:p','imap://127.0.0.1:18143/INBOX;UID=1' -OutDirectory fixtures\imap-fetch

    Serves one IMAP session; transcript.txt shows CAPABILITY, AUTHENTICATE PLAIN, SELECT
    INBOX, UID FETCH 1 BODY[] and LOGOUT with their tagged replies, and stdout.bin the
    message curl printed.

.EXAMPLE
    .\Record-CurlExchange.ps1 -Port 18110 -Pop3 -CurlArgs '-sS','-u','u:p','pop3://127.0.0.1:18110/1' -OutDirectory fixtures\pop3-retr

    Serves one POP3 session; transcript.txt shows CAPA, AUTH PLAIN, RETR 1 with the
    dot-stuffed message and QUIT, and stdout.bin the message curl printed.

.EXAMPLE
    .\Record-CurlExchange.ps1 -Port 18389 -Script ldap-bind-search.txt -CurlArgs 'ldap://127.0.0.1:18389/dc=example' -OutDirectory fixtures\ldap-search

    Runs the steps in ldap-bind-search.txt (the example under .PARAMETER Script);
    request.bin then holds curl's BindRequest and SearchRequest, and transcript.txt both
    directions as hex.

.EXAMPLE
    pwsh -File .\Record-CurlExchange.ps1 -Tls -Http2 -ProxyStatus 200 -Port 18443 -ListenAddress 172.26.96.1 -Response 'HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello' -Curl wsl.exe -CurlArgs '-d','Ubuntu','--','curl','-v','--proxy-insecure','--proxy-http2','-p','-x','https://172.26.96.1:18443','http://example.test/' -OutDirectory fixtures\h2-proxy-tunnel

    Stands in for an HTTP/2 HTTPS proxy on the Windows host's WSL address for Linux curl;
    transcript.txt shows the CONNECT stream's decoded ":method: CONNECT" and ":authority:
    example.test:80", the 200, and the GET curl sent through the tunnel, and stdout.bin
    holds hello.
#>
[CmdletBinding()]
param(
    [ValidateRange(0, 65535)] [int] $Port = 0,
    [string[]] $Response = @('HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n'),
    [Parameter(Mandatory = $true)] [AllowEmptyString()] [string[]] $CurlArgs,
    [Parameter(Mandatory = $true)] [string] $OutDirectory,
    [ValidateRange(1, 1000)] [int] $Connections = 1,
    [ValidateRange(0, 600000)] [int] $ResponseDelayMilliseconds = 0,
    [switch] $ServeConcurrently,
    [int[]] $ConcurrentAnswerDelayMilliseconds = @(0),
    [switch] $Reset,
    [switch] $ResetAfterResponse,
    [switch] $TlsRequestClientCertificate,
    [switch] $ResetWithoutDraining,
    [switch] $HalfCloseAfterResponse,
    [ValidateRange(0, 1000)] [int] $RefuseAfterConnection = 0,
    [ValidateRange(1, 600000)] [int] $RefuseMilliseconds = 6000,
    [ValidateRange(0, 600000)] [int] $HoldOpenMilliseconds = 0,
    [ValidateRange(0, 1000)] [int] $AnswerHeldRequests = 0,
    [ValidateRange(-1, [int]::MaxValue)] [int] $RespondAfterBodyBytes = -1,
    [ValidateRange(1, 600000)] [int] $RequestReadMilliseconds = 1000,
    [string] $StandardInput = '',
    [switch] $Ftp,
    [string[]] $FtpReply = @(),
    [string[]] $FtpProxyReply = @(),
    [switch] $FtpCccAwaitsCloseNotify,
    [string] $FtpData = '',
    [ValidateRange(1, 600000)] [int] $FtpIdleMilliseconds = 5000,
    [ValidateRange(0, 600000)] [int] $FtpDataHoldMilliseconds = 0,
    [switch] $FtpDataReset,
    [switch] $FtpDataKeepOpen,
    [switch] $FtpDialBeforeOpening,
    [switch] $Smtp,
    [string[]] $SmtpReply = @(),
    [ValidateRange(1, 600000)] [int] $SmtpIdleMilliseconds = 5000,
    [switch] $Imap,
    [string[]] $ImapReply = @(),
    [string] $ImapMessage = 'From: sender@example.com\r\nTo: recipient@example.com\r\nSubject: Recorded\r\n\r\nHello from the recorder.\r\n',
    [ValidateRange(1, 600000)] [int] $ImapIdleMilliseconds = 5000,
    [switch] $Pop3,
    [string[]] $Pop3Reply = @(),
    [string] $Pop3Message = 'From: sender@example.com\r\nTo: recipient@example.com\r\nSubject: Recorded\r\n\r\nHello from the recorder.\r\n.A line that starts with a dot.\r\n',
    [ValidateRange(1, 600000)] [int] $Pop3IdleMilliseconds = 5000,
    [switch] $Tftp,
    [string] $TftpData = 'hello\n',
    [string[]] $TftpReply = @(),
    [switch] $TftpNoOack,
    [ValidateRange(1, 600000)] [int] $TftpIdleMilliseconds = 15000,
    [string] $Script,
    [ValidateRange(1, 600000)] [int] $ScriptIdleMilliseconds = 5000,
    [ValidateRange(1, 600000)] [int] $ScriptGapMilliseconds = 250,
    [switch] $Tls,
    [switch] $TlsCloseNotify,
    [string] $TlsRootCertificateFile,
    [switch] $TlsCorruptSignature,
    [string] $TlsEmptyCrlFile,
    [string] $TlsRevokingCrlFile,
    [string] $TlsPublicKeyFile,
    [switch] $Http2,
    [ValidateSet('', 'h2c-upgrade', 'h2c-upgrade-ignored', 'prior-knowledge', 'alpn')] [string] $Http2Origin = '',
    [ValidateRange(100, 999)] [int] $ProxyStatus = 200,
    [ValidateSet('h2', 'http/1.1')] [string] $ProxyAlpn = 'h2',
    [int] $Http2ResetCode = -1,
    [ValidatePattern('^(|push|nostatus|status:.*)$')] [string] $Http2Answer = '',
    [switch] $Http2NoSettings,
    [switch] $Http3StalledOrigin,
    [switch] $Http3EndStream,
    [ValidateRange(-1, 4611686018427387903)] [long] $Http3ResetCode = -1,
    [switch] $Http3ResetBeforeAnswer,
    [string[]] $Http3Frames = @(),
    [string[]] $Http2HeaderField = @(),
    [string[]] $Http2Frames = @(),
    [string] $Curl,
    [System.Net.IPAddress] $ListenAddress = [System.Net.IPAddress]::Loopback,
    [switch] $NoServer,
    [switch] $UdpSink,
    [int[]] $DnsPort = @(),
    [int[]] $DnsSilentPort = @(),
    [System.Net.IPAddress[]] $DnsAnswerAddress = @([System.Net.IPAddress]::Loopback),
    [switch] $DnsTruncate,
    [ValidateRange(0, 15)] [int] $DnsResponseCode = 0,
    [int[]] $DohPort = @(),
    [ValidateRange(100, 999)] [int] $DohStatus = 200,
    [string] $DohBody = '',
    [ValidateRange(-1, 15)] [int] $DohAaaaResponseCode = -1,
    [string] $DnsEchConfigList = '',
    [string] $UnixSocket
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# powershell -File binds '-sS','http://...' as the one string "-sS,http://..."; only then
# is the invocation line empty, so only then is that string split back into its elements.
if ([string]::IsNullOrEmpty($MyInvocation.Line) -and $CurlArgs.Count -eq 1) { $CurlArgs = $CurlArgs[0].Split(',') }
if ($NoServer -and ($Ftp -or $Smtp -or $Imap -or $Pop3 -or $Script -or $Tls)) { throw '-NoServer runs no server, so it cannot be combined with -Ftp, -Smtp, -Imap, -Pop3, -Script or -Tls.' }
if (@($Ftp, $Smtp, $Imap, $Pop3, [bool] $Script | Where-Object { $_ }).Count -gt 1) { throw '-Ftp, -Smtp, -Imap, -Pop3 and -Script each serve a whole session; give one of them.' }
if ($UnixSocket -and ($NoServer -or $Ftp -or $Smtp -or $Imap -or $Pop3 -or $Script -or $Tls -or $UdpSink)) { throw '-UnixSocket serves HTTP only, so it cannot be combined with -NoServer, -Ftp, -Smtp, -Imap, -Pop3, -Script, -Tls or -UdpSink.' }
if (-not $NoServer -and -not $UnixSocket -and $Port -eq 0) { throw '-Port is required unless -NoServer is given: the URL in CurlArgs must name the port the server listens on.' }
if ($UdpSink -and $Port -eq 0) { throw '-UdpSink binds UDP on -Port, so -Port is required with it.' }
if ($Tftp -and ($Ftp -or $Smtp -or $Imap -or $Pop3 -or $Script -or $Tls -or $NoServer -or $UnixSocket -or $UdpSink)) { throw '-Tftp serves one TFTP transfer on UDP -Port, so it cannot be combined with -Ftp, -Smtp, -Imap, -Pop3, -Script, -Tls, -NoServer, -UnixSocket or -UdpSink.' }
if (@($DnsSilentPort | Where-Object { $DnsPort -notcontains $_ }).Count -gt 0) { throw '-DnsSilentPort names a port -DnsPort does not; give each silent port in -DnsPort too.' }
if ($Http2Origin) { $Http2 = [switch] $true }
if ($Http2Answer -and -not $Http2Origin) { throw '-Http2Answer answers an HTTP/2 origin, so it needs -Http2Origin.' }
if ($Http2Origin -eq 'alpn' -and -not $Tls) { throw '-Http2Origin alpn is an HTTPS origin that picks h2 or http/1.1 by ALPN, so it needs -Tls.' }
if ($Http2Origin -and $Http2Origin -ne 'alpn' -and $Tls) { throw '-Http2Origin h2c-upgrade, h2c-upgrade-ignored and prior-knowledge are plain TCP, so they cannot be combined with -Tls.' }
if ($Http2 -and -not $Tls -and -not $Http2Origin) { throw '-Http2 is an HTTPS proxy that picks h2 by ALPN, so it needs -Tls.' }
if ($Http2 -and ($Ftp -or $Smtp -or $Imap -or $Pop3 -or $Script -or $NoServer -or $UnixSocket -or $Tftp)) { throw '-Http2 serves one HTTPS proxy connection, so it cannot be combined with -Ftp, -Smtp, -Imap, -Pop3, -Script, -NoServer, -UnixSocket or -Tftp.' }
if ($Http2 -and $PSVersionTable.PSVersion.Major -lt 7) { throw '-Http2 needs PowerShell 7 (pwsh): Windows PowerShell 5.1''s .NET Framework cannot pick a protocol by ALPN as a TLS server.' }

if ($Http3StalledOrigin -and ($Http2 -or $Ftp -or $Smtp -or $Imap -or $Pop3 -or $Script -or $Tls -or $NoServer -or $UnixSocket -or $Tftp -or $UdpSink)) { throw '-Http3StalledOrigin serves HTTP/3 on UDP -Port, so it cannot be combined with -Http2, -Http2Origin, -Ftp, -Smtp, -Imap, -Pop3, -Script, -Tls, -NoServer, -UnixSocket, -Tftp or -UdpSink.' }
if ($Http3StalledOrigin -and $PSVersionTable.PSVersion.Major -lt 7) { throw '-Http3StalledOrigin needs PowerShell 7 (pwsh): Windows PowerShell 5.1''s .NET Framework has no System.Net.Quic.' }
if ($Http3EndStream -and -not $Http3StalledOrigin) { throw '-Http3EndStream ends the streams of -Http3StalledOrigin, so it needs that switch.' }
if ($Http3ResetCode -ge 0 -and -not $Http3StalledOrigin) { throw '-Http3ResetCode resets a stream of -Http3StalledOrigin, so it needs that switch.' }
if ($Http3Frames.Count -gt 0 -and -not $Http3StalledOrigin) { throw '-Http3Frames answers for -Http3StalledOrigin, so it needs that switch.' }
if ($Http3ResetBeforeAnswer -and $Http3ResetCode -lt 0) { throw '-Http3ResetBeforeAnswer resets with the code of -Http3ResetCode, so it needs that parameter.' }

function Get-ReferenceCurlPath {
    # Git for Windows ships its curl in <Git>\ucrt64\bin from 2.56.0 (curl 8.22.0) and in
    # <Git>\mingw64\bin before it; git.exe lives in <Git>\cmd or <Git>\bin.
    $roots = @()
    $git = Get-Command git.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $git) { $roots += Split-Path (Split-Path $git.Source -Parent) -Parent }
    if ($env:ProgramFiles) { $roots += Join-Path $env:ProgramFiles 'Git' }
    foreach ($root in $roots) {
        foreach ($folder in 'ucrt64\bin', 'mingw64\bin') {
            $candidate = Join-Path (Join-Path $root $folder) 'curl.exe'
            if (Test-Path -LiteralPath $candidate) { return $candidate }
        }
    }
    throw 'The reference curl (Git for Windows ucrt64\bin\curl.exe or mingw64\bin\curl.exe) was not found; pass -Curl.'
}

function ConvertFrom-EscapedResponse {
    param([string] $Text)
    $bytes = New-Object System.Collections.Generic.List[byte]
    $index = 0
    while ($index -lt $Text.Length) {
        $character = $Text[$index]
        if ($character -ne '\') {
            if ([int] $character -gt 255) { throw "Response character U+$(([int] $character).ToString('X4')) is not Latin-1." }
            $bytes.Add([byte] [int] $character)
            $index++
            continue
        }
        if ($index + 1 -ge $Text.Length) { throw 'Response ends with a lone backslash.' }
        $escape = $Text[$index + 1]
        switch -CaseSensitive ([string] $escape) {
            'r' { $bytes.Add(13); $index += 2 }
            'n' { $bytes.Add(10); $index += 2 }
            't' { $bytes.Add(9); $index += 2 }
            '0' { $bytes.Add(0); $index += 2 }
            '\' { $bytes.Add(92); $index += 2 }
            '"' { $bytes.Add(34); $index += 2 }
            "'" { $bytes.Add(39); $index += 2 }
            'x' {
                $hex = if ($index + 4 -le $Text.Length) { $Text.Substring($index + 2, 2) } else { '' }
                if ($hex -notmatch '^[0-9A-Fa-f]{2}$') { throw "Response has a malformed \x escape at index $index." }
                $bytes.Add([Convert]::ToByte($hex, 16))
                $index += 4
            }
            default { throw "Response has an unknown escape \$escape at index $index." }
        }
    }
    return , $bytes.ToArray()
}

function ConvertTo-CommandLineArgument {
    # Quotes one argument so CommandLineToArgvW (and the C runtime) reads it back unchanged.
    param([string] $Argument)
    if ($Argument.Length -gt 0 -and $Argument -notmatch '[\s"]') { return $Argument }
    $builder = New-Object System.Text.StringBuilder
    [void] $builder.Append('"')
    $backslashes = 0
    foreach ($character in $Argument.ToCharArray()) {
        if ($character -eq '\') { $backslashes++; continue }
        if ($character -eq '"') {
            [void] $builder.Append('\', 2 * $backslashes + 1)
        } elseif ($backslashes -gt 0) {
            [void] $builder.Append('\', $backslashes)
        }
        $backslashes = 0
        [void] $builder.Append($character)
    }
    if ($backslashes -gt 0) { [void] $builder.Append('\', 2 * $backslashes) }
    [void] $builder.Append('"')
    return $builder.ToString()
}

# The size of every read the HTTP server makes, "<connection> <bytes>", written to reads.txt.
$readSizes = [System.Collections.Generic.List[string]]::new()

# The server runs in its own runspace so curl can run in this one. It returns one
# byte array per connection served.
$serveConnections = {
    param($Listener, $ResponseBytes, [int] $ConnectionCount, [int] $DelayMilliseconds, [bool] $ResetConnections, [int] $EarlyResponseBodyBytes, $TlsCertificate, [int] $HoldOpen, [bool] $CloseNotify, [int] $AnswerHeld, [bool] $ResetAfterAnswer, [bool] $HalfClose, [int] $RequestRead, [int] $RefuseAfter, [int] $RefuseFor, [System.Collections.Generic.List[string]] $ReadSizes, [bool] $AskForClientCertificate, [bool] $ResetUnread)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)

    function Test-RequestComplete {
        param([byte[]] $Received, [int] $Length)
        $text = $latin1.GetString($Received, 0, $Length)
        $headerEnd = $text.IndexOf("`r`n`r`n")
        if ($headerEnd -lt 0) { return $false }
        $bodyStart = $headerEnd + 4
        if ($EarlyResponseBodyBytes -ge 0) { return ($Length - $bodyStart) -ge $EarlyResponseBodyBytes }
        $headers = $text.Substring(0, $headerEnd)
        # Chunked wins over Content-Length, as in upstream's sws.c and RFC 9112 section 6.3.
        if ($headers -match '(?im)^Transfer-Encoding:.*\bchunked\b') {
            $body = $text.Substring($bodyStart)
            return $body.StartsWith("0`r`n`r`n") -or $body.EndsWith("`r`n0`r`n`r`n")
        }
        $contentLength = [regex]::Match($headers, '(?im)^Content-Length:[ \t]*(\d+)[ \t]*\r?$')
        if ($contentLength.Success) {
            return ($Length - $bodyStart) -ge [long] $contentLength.Groups[1].Value
        }
        return $true
    }

    $requests = New-Object System.Collections.Generic.List[object]
    for ($served = 0; $served -lt $ConnectionCount; $served++) {
        if ($RefuseAfter -gt 0 -and $served -eq $RefuseAfter) {
            $Listener.Stop()
            [System.Threading.Thread]::Sleep($RefuseFor)
            $Listener.Start()
        }
        try {
            $client = $Listener.AcceptTcpClient()
        } catch {
            break  # The listener was stopped: curl exited without opening this connection.
        }
        if ($ResetConnections) {
            # Close(0) on the socket sends RST alone; TcpClient.Close shuts down first, sending FIN.
            $client.Client.Close(0)
            $client.Close()
            $requests.Add([byte[]] @())
            continue
        }
        try {
            $stream = $client.GetStream()
            if ($null -ne $TlsCertificate) {
                $acceptAnyCertificate = if ($AskForClientCertificate) { [System.Net.Security.RemoteCertificateValidationCallback] { $true } } else { $null }
                $stream = New-Object System.Net.Security.SslStream($stream, $false, $acceptAnyCertificate)
                $stream.ReadTimeout = 5000
                try {
                    $stream.AuthenticateAsServer($TlsCertificate, $AskForClientCertificate, [System.Security.Authentication.SslProtocols]::Tls12, $false)
                } catch {
                    # curl refused the certificate or hung up mid-handshake: nothing was sent.
                    $requests.Add([byte[]] @())
                    continue
                }
            }
            $stream.ReadTimeout = if ($EarlyResponseBodyBytes -ge 0) { 5000 } else { $RequestRead }
            $buffer = New-Object byte[] 65536
            $received = New-Object System.IO.MemoryStream
            while (-not (Test-RequestComplete -Received $received.GetBuffer() -Length ([int] $received.Length))) {
                try {
                    $count = $stream.Read($buffer, 0, $buffer.Length)
                } catch [System.IO.IOException] {
                    break  # The read wait passed without a byte: take what arrived.
                }
                if ($count -le 0) { break }
                $ReadSizes.Add("$served $count")
                $received.Write($buffer, 0, $count)
            }
            if ($DelayMilliseconds -gt 0) { [System.Threading.Thread]::Sleep($DelayMilliseconds) }
            [byte[]] $response = $ResponseBytes[[Math]::Min($served, $ResponseBytes.Count - 1)]
            # Stopped before the answer: curl can reconnect as soon as it reads it, and must be refused (BL-7641).
            if ($RefuseAfter -gt 0 -and $served -eq $RefuseAfter - 1) { $Listener.Stop() }
            try {
                $stream.Write($response, 0, $response.Length)
                $stream.Flush()
            } catch [System.IO.IOException] {
                # curl already closed its end; the request is still worth recording.
            }
            if ($ResetUnread) {
                $requests.Add($received.ToArray())
                $client.Client.Close(0)
                continue
            }
            if ($EarlyResponseBodyBytes -ge 0) {
                # Answered mid-body: record whatever curl goes on sending until it stops.
                $stream.ReadTimeout = 2000
                while ($true) {
                    try {
                        $count = $stream.Read($buffer, 0, $buffer.Length)
                    } catch [System.IO.IOException] {
                        break
                    }
                    if ($count -le 0) { break }
                    $received.Write($buffer, 0, $count)
                }
            }
            if ($HalfClose) { $client.Client.Shutdown([System.Net.Sockets.SocketShutdown]::Send) }  # FIN, then keep reading (BL-2018).
            if ($HoldOpen -gt 0) {
                # Held open: wait for curl to hang up, recording what it still sends and
                # answering up to $AnswerHeld more requests with the responses after this one.
                $stream.ReadTimeout = $HoldOpen
                $answered = 0
                $nextRequestStart = [int] $received.Length
                while ($true) {
                    try {
                        $count = $stream.Read($buffer, 0, $buffer.Length)
                    } catch [System.IO.IOException] {
                        break
                    }
                    if ($count -le 0) { break }
                    $ReadSizes.Add("$served $count")
                    $received.Write($buffer, 0, $count)
                    [byte[]] $pending = $received.ToArray()[$nextRequestStart..([int] $received.Length - 1)]
                    if ($answered -lt $AnswerHeld -and (Test-RequestComplete -Received $pending -Length $pending.Length)) {
                        $answered++
                        $nextRequestStart = [int] $received.Length
                        [byte[]] $heldResponse = $ResponseBytes[[Math]::Min($served + $answered, $ResponseBytes.Count - 1)]
                        $stream.Write($heldResponse, 0, $heldResponse.Length)
                        $stream.Flush()
                    }
                }
            }
            $requests.Add($received.ToArray())
            if ($CloseNotify -and $stream -is [System.Net.Security.SslStream]) {
                try { $stream.ShutdownAsync().Wait() } catch { }  # curl may have hung up already.
            }
        } finally {
            # Close(0) on the socket sends RST alone; TcpClient.Close shuts down first, sending FIN.
            if ($ResetAfterAnswer) { $client.Client.Close(0) }
            $client.Close()
        }
    }
    return , $requests.ToArray()
}

# -ServeConcurrently: one loop over every open connection, so one that waits for its answer
# holds up no other. It returns the bytes of each connection in the order they were opened.
$serveConcurrentConnections = {
    param($Listener, $ResponseBytes, [int[]] $AnswerDelays, [System.Text.StringBuilder] $Transcript)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $connections = New-Object System.Collections.Generic.List[object]
    $buffer = New-Object byte[] 65536
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $answered = 0
    while ($true) {
        try {
            while ($Listener.Pending()) {
                $connections.Add([pscustomobject] @{ Client = $Listener.AcceptTcpClient(); Received = New-Object System.IO.MemoryStream; Start = 0; Answer = $null; Due = 0; Open = $true })
                [void] $Transcript.Append("= $($clock.ElapsedMilliseconds) ms: connection $($connections.Count) opened`r`n")
            }
        } catch [System.InvalidOperationException] {
            break  # The listener was stopped: curl has exited.
        }
        for ($index = 0; $index -lt $connections.Count; $index++) {
            $connection = $connections[$index]
            if (-not $connection.Open) { continue }
            try {
                if ($connection.Client.Client.Poll(0, [System.Net.Sockets.SelectMode]::SelectRead)) {
                    $count = $connection.Client.GetStream().Read($buffer, 0, $buffer.Length)
                    if ($count -le 0) {
                        $connection.Open = $false
                        [void] $Transcript.Append("= $($clock.ElapsedMilliseconds) ms: curl closed connection $($index + 1)`r`n")
                        continue
                    }
                    $connection.Received.Write($buffer, 0, $count)
                }
                if ($null -eq $connection.Answer) {
                    $pending = $latin1.GetString($connection.Received.ToArray(), $connection.Start, [int] $connection.Received.Length - $connection.Start)
                    if ($pending.Contains("`r`n`r`n")) {
                        [void] $Transcript.Append("= $($clock.ElapsedMilliseconds) ms: request $($answered + 1) on connection $($index + 1): $($pending.Split("`r`n")[0])`r`n")
                        $connection.Answer = $ResponseBytes[[Math]::Min($answered, $ResponseBytes.Count - 1)]
                        $connection.Due = $clock.ElapsedMilliseconds + $AnswerDelays[[Math]::Min($answered, $AnswerDelays.Count - 1)]
                        $connection.Start = [int] $connection.Received.Length
                        $answered++
                    }
                }
                if ($null -ne $connection.Answer -and $clock.ElapsedMilliseconds -ge $connection.Due) {
                    $connection.Client.GetStream().Write($connection.Answer, 0, $connection.Answer.Length)
                    $connection.Answer = $null
                    [void] $Transcript.Append("= $($clock.ElapsedMilliseconds) ms: answered connection $($index + 1)`r`n")
                }
            } catch [System.IO.IOException] {
                $connection.Open = $false
            }
        }
        Start-Sleep -Milliseconds 5
    }
    $requests = New-Object System.Collections.Generic.List[object]
    foreach ($connection in $connections) {
        $requests.Add($connection.Received.ToArray())
        $connection.Client.Close()
    }
    return , $requests.ToArray()
}

# Helpers the line-at-a-time sessions (-Ftp, -Smtp, -Imap and -Pop3) dot-source into their runspace.
# They pass as text, since a script block invoked in another runspace would run back in
# this one, which is busy waiting for curl. They read $TlsCertificate and $Overrides
# from the session that dot-sources them.
$sessionHelpers = {
    # Serves TLS 1.2 over $Stream with the throwaway certificate, as the server side.
    function Wrap-Tls {
        param($Stream, [switch] $OfferHttp2)
        $secure = New-Object System.Net.Security.SslStream($Stream, $false)
        if ($OfferHttp2) {
            $options = [System.Net.Security.SslServerAuthenticationOptions]::new()
            $options.ServerCertificate = $TlsCertificate
            $options.EnabledSslProtocols = [System.Security.Authentication.SslProtocols]::Tls12
            $options.ApplicationProtocols = [System.Collections.Generic.List[System.Net.Security.SslApplicationProtocol]]::new()
            $options.ApplicationProtocols.Add([System.Net.Security.SslApplicationProtocol]::Http2)
            $null = $secure.AuthenticateAsServerAsync($options, [System.Threading.CancellationToken]::None).GetAwaiter().GetResult()
        } else {
            $secure.AuthenticateAsServer($TlsCertificate, $false, [System.Security.Authentication.SslProtocols]::Tls12, $false)
        }
        return $secure
    }

    # Several overrides for one verb are used in turn; the last one repeats.
    function Get-Override {
        param([string] $Verb)
        $replies = $Overrides[$Verb]
        if ($replies.Count -gt 1) {
            $reply = $replies[0]
            $replies.RemoveAt(0)
            return $reply
        }
        return $replies[0]
    }
}

# The -Ftp server: one control connection, answered a line at a time, with a passive
# data listener for RETR, LIST, STOR and APPE. It returns the control bytes curl sent, as
# one array, writes the two-way transcript into $Transcript, and the bytes uploaded on
# STOR and APPE data connections into $UploadedData.
$serveFtpSession = {
    param($Listener, [hashtable] $Overrides, [byte[]] $DataBytes, [System.Text.StringBuilder] $Transcript, [System.IO.MemoryStream] $UploadedData, $TlsCertificate, [bool] $ImplicitTls, [int] $ControlIdleMilliseconds, [System.Net.IPAddress] $ListenAddress, [string] $SessionHelpers, [int] $DataHoldMilliseconds, [bool] $FtpCccAwaitsCloseNotify, [bool] $DataReset, [bool] $DialBeforeOpening, [bool] $DataKeepOpen, [string[]] $ProxyReplies)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    . ([scriptblock]::Create($SessionHelpers))
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $received = New-Object System.IO.MemoryStream
    $dataListener = New-Object System.Net.Sockets.TcpListener($ListenAddress, 0)
    $dataListener.Start()
    # -FtpDataKeepOpen data connections, held until the session ends.
    $keptOpen = [System.Collections.Generic.List[System.IDisposable]]::new()
    $dataPort = ([System.Net.IPEndPoint] $dataListener.LocalEndpoint).Port
    $restOffset = [long] 0
    # Set by EPRT or PORT: the address curl listens on, which the data connection then
    # dials instead of waiting on the passive listener (BL-437).
    $activeEndPoint = $null
    # Set by PROT P, and by implicit TLS until a PROT C: data connections are TLS (BL-437).
    $protectData = $ImplicitTls

    # -FtpProxyReply: reads one CONNECT head and answers it with the next entry; true for a 2xx.
    $proxyReplyQueue = [System.Collections.Generic.Queue[string]]::new([string[]] @($ProxyReplies | Where-Object { $_ }))
    $isProxy = $proxyReplyQueue.Count -gt 0
    $tunneled = $null
    function Answer-Connect {
        param($Stream)
        $head = ''
        while (-not $head.EndsWith("`r`n`r`n")) {
            $byte = $Stream.ReadByte()
            if ($byte -lt 0) { return $null }
            $head += [char] $byte
        }
        foreach ($line in ($head.TrimEnd() -split "`r`n")) { [void] $Transcript.Append("> $line`r`n") }
        $reply = if ($proxyReplyQueue.Count -gt 0) { $proxyReplyQueue.Dequeue() } else { 'HTTP/1.1 200 OK\r\n\r\n' }
        $reply = $reply.Replace('\r', "`r").Replace('\n', "`n")
        $bytes = $latin1.GetBytes($reply)
        $Stream.Write($bytes, 0, $bytes.Length)
        $Stream.Flush()
        [void] $Transcript.Append("< $($reply.Split("`r")[0])`r`n")
        return $reply -match '^HTTP/1\.\d 2'
    }

    # After an EPSV or PASV reply, takes curl's data CONNECT on the proxy port.
    function Open-Tunnel {
        $accept = $Listener.AcceptTcpClientAsync()
        if (-not $accept.Wait(5000)) { return $null }
        $tunnel = $accept.Result.GetStream()
        $tunnel.ReadTimeout = $ControlIdleMilliseconds
        # A refused CONNECT may be sent again on the same connection, as after a 407.
        do {
            try { $opened = Answer-Connect -Stream $tunnel } catch [System.IO.IOException] { $opened = $null }
            if ($opened) { return $accept.Result }
        } while ($null -ne $opened)
        $accept.Result.Close()
        return $null
    }

    # Answers CCC's acceptance: sends close_notify and hands back the plain network stream
    # the TLS layer ran over, with the first byte curl sends next (BL-636). A TLS alert
    # record there (0x15) is curl's close_notify, read and dropped; anything else is the
    # first byte of a plain command, handed back to be read as one. -1 when curl sent
    # nothing within the idle time or hung up.
    function Clear-ControlTls {
        param($Secure, $Plain)
        if (-not $FtpCccAwaitsCloseNotify) { $Secure.ShutdownAsync().Wait() }
        $Plain.ReadTimeout = $ControlIdleMilliseconds
        $first = -1
        try { $first = $Plain.ReadByte() } catch [System.IO.IOException] { }
        $suffix = " without curl's close_notify"
        if ($first -eq 0x15) {
            $header = New-Object byte[] 4
            $read = 0
            while ($read -lt 4) { $read += $Plain.Read($header, $read, 4 - $read) }
            $length = $header[2] * 256 + $header[3]
            $alert = New-Object byte[] $length
            $read = 0
            while ($read -lt $length) { $read += $Plain.Read($alert, $read, $length - $read) }
            $suffix = ''
            $first = -1
        }
        if ($FtpCccAwaitsCloseNotify) { $Secure.ShutdownAsync().Wait() }
        [void] $Transcript.Append("= TLS cleared from the control connection$suffix`r`n")
        return @($Plain, $first)
    }

    # Opens the data connection: dials curl's EPRT/PORT address in active mode, otherwise
    # accepts on the passive listener; either way wrapped in TLS once PROT P was accepted.
    function Open-DataConnection {
        param([string] $Verb, $ActiveEndPoint, [bool] $Protect)
        if ($null -ne $tunneled) {
            $dataClient = $tunneled
        } elseif ($null -ne $ActiveEndPoint) {
            $dataClient = New-Object System.Net.Sockets.TcpClient($ActiveEndPoint.AddressFamily)
            $dataClient.Connect($ActiveEndPoint)
        } else {
            $accept = $dataListener.AcceptTcpClientAsync()
            if (-not $accept.Wait(5000)) { throw "curl sent $Verb but opened no data connection within five seconds." }
            $dataClient = $accept.Result
        }
        $dataStream = $dataClient.GetStream()
        if ($Protect) { $dataStream = Wrap-Tls -Stream $dataStream }
        return @($dataClient, $dataStream)
    }

    # EPRT |1|127.0.0.1|5000| or PORT 127,0,0,1,19,136, as an IPEndPoint.
    function ConvertFrom-ActiveCommand {
        param([string] $Verb, [string] $Argument)
        if ($Verb -eq 'EPRT') {
            $fields = $Argument.Split($Argument[0])
            return New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Parse($fields[2]), [int] $fields[3])
        }
        $numbers = $Argument.Split(',')
        $activePort = [int] $numbers[4] * 256 + [int] $numbers[5]
        return New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Parse(($numbers[0..3] -join '.')), $activePort)
    }

    function Send-Reply {
        param($Stream, [string] $Reply)
        $Reply = $Reply.Replace('{DATAPORT_HI}', [string] [Math]::Floor($dataPort / 256)).Replace('{DATAPORT_LO}', [string] ($dataPort % 256)).Replace('{DATAPORT}', [string] $dataPort)
        # A {PAUSE} line sends the lines before it, waits a second, then sends the rest (CGR-099).
        $parts = $Reply -split [regex]::Escape("`r`n{PAUSE}`r`n")
        for ($index = 0; $index -lt $parts.Length; $index++) {
            if ($index -gt 0) {
                [System.Threading.Thread]::Sleep(1000)
                [void] $Transcript.Append("= paused 1000 ms`r`n")
            }
            $bytes = $latin1.GetBytes($parts[$index] + "`r`n")
            $Stream.Write($bytes, 0, $bytes.Length)
            $Stream.Flush()
            foreach ($line in ($parts[$index] -split "`r`n")) { [void] $Transcript.Append("< $line`r`n") }
        }
    }

    try {
        try {
            $client = $Listener.AcceptTcpClient()
        } catch {
            return , @(, $received.ToArray())
        }
        try {
            $stream = $client.GetStream()
            $plainStream = $stream
            if ($ImplicitTls) { $stream = Wrap-Tls -Stream $stream }
            $stream.ReadTimeout = $ControlIdleMilliseconds
            while ($isProxy -and -not (Answer-Connect -Stream $stream)) { if ($proxyReplyQueue.Count -eq 0) { break } }
            $greeting = if ($Overrides.ContainsKey('GREETING')) { Get-Override -Verb 'GREETING' } else { '220 Recorder ready' }
            if ($greeting -cne 'STALL') { Send-Reply -Stream $stream -Reply $greeting }
            $line = New-Object System.IO.MemoryStream
            # The first plain byte Clear-ControlTls read after CCC, or -1.
            $pendingByte = -1
            while ($true) {
                try {
                    $next = if ($pendingByte -ge 0) { $pendingByte } else { $stream.ReadByte() }
                    $pendingByte = -1
                } catch [System.IO.IOException] {
                    break  # FtpIdleMilliseconds without a byte: curl is done with us.
                }
                if ($next -lt 0) { break }
                $received.WriteByte([byte] $next)
                $line.WriteByte([byte] $next)
                if ($next -ne 10) { continue }
                $command = $latin1.GetString($line.ToArray()).TrimEnd("`r", "`n")
                $line.SetLength(0)
                [void] $Transcript.Append("> $command`r`n")
                $verb = ($command -split ' ', 2)[0].ToUpperInvariant()
                $argument = if ($command.Contains(' ')) { ($command -split ' ', 2)[1] } else { '' }
                if ($Overrides.ContainsKey($verb)) {
                    $override = Get-Override -Verb $verb
                    if ($override -ceq 'CLOSE') { break }  # Hang up instead of replying.
                    if ($override -ceq 'STALL') { continue }  # Answer nothing; curl waits (BL-512).
                    Send-Reply -Stream $stream -Reply $override
                    if ($verb -eq 'QUIT') { break }
                    # A refused PROT leaves the data connections in plaintext.
                    if ($verb -eq 'PROT') { $protectData = $override.StartsWith('2') -and $argument -ceq 'P' }
                    if ($verb -eq 'AUTH' -and $override.StartsWith('234')) {
                        $stream = Wrap-Tls -Stream $stream
                        $stream.ReadTimeout = $ControlIdleMilliseconds
                        [void] $Transcript.Append("= TLS handshake completed on the control connection`r`n")
                    }
                    # curl clears TLS after any CCC reply below 500.
                    if ($verb -eq 'CCC' -and $override -match '^[1-4]' -and $stream -is [System.Net.Security.SslStream]) {
                        $stream, $pendingByte = Clear-ControlTls -Secure $stream -Plain $plainStream
                    }
                    continue
                }
                switch ($verb) {
                    'AUTH' {
                        Send-Reply -Stream $stream -Reply '234 AUTH accepted'
                        $stream = Wrap-Tls -Stream $stream
                        $stream.ReadTimeout = $ControlIdleMilliseconds
                        [void] $Transcript.Append("= TLS handshake completed on the control connection`r`n")
                    }
                    'PBSZ' { Send-Reply -Stream $stream -Reply '200 PBSZ=0' }
                    'CCC' {
                        Send-Reply -Stream $stream -Reply '200 CCC command successful'
                        if ($stream -is [System.Net.Security.SslStream]) { $stream, $pendingByte = Clear-ControlTls -Secure $stream -Plain $plainStream }
                    }
                    'PROT' {
                        $protectData = $argument -ceq 'P'
                        Send-Reply -Stream $stream -Reply "200 Protection level set to $argument"
                    }
                    { $_ -eq 'EPRT' -or $_ -eq 'PORT' } {
                        $activeEndPoint = ConvertFrom-ActiveCommand -Verb $verb -Argument $argument
                        Send-Reply -Stream $stream -Reply "200 $verb command successful"
                    }
                    'USER' { Send-Reply -Stream $stream -Reply '331 Password required' }
                    'PASS' { Send-Reply -Stream $stream -Reply '230 Logged in' }
                    'PWD' { Send-Reply -Stream $stream -Reply '257 "/" is current directory' }
                    'CWD' { Send-Reply -Stream $stream -Reply '250 OK' }
                    'TYPE' { Send-Reply -Stream $stream -Reply '200 Type set' }
                    'SIZE' { Send-Reply -Stream $stream -Reply "213 $($DataBytes.Length)" }
                    'MDTM' { Send-Reply -Stream $stream -Reply '213 20260927123456' }
                    'REST' {
                        $restOffset = [long] ($command -split ' ', 2)[1]
                        Send-Reply -Stream $stream -Reply "350 Restarting at $restOffset"
                    }
                    'EPSV' {
                        Send-Reply -Stream $stream -Reply "229 Entering Extended Passive Mode (|||$dataPort|)"
                        if ($isProxy) { $tunneled = Open-Tunnel }
                    }
                    'PASV' {
                        Send-Reply -Stream $stream -Reply "227 Entering Passive Mode ($($ListenAddress.ToString().Replace('.', ',')),$([Math]::Floor($dataPort / 256)),$($dataPort % 256))"
                        if ($isProxy) { $tunneled = Open-Tunnel }
                    }
                    { $_ -eq 'RETR' -or $_ -eq 'LIST' -or $_ -eq 'NLST' } {
                        $opening = if ($Overrides.ContainsKey('RETROPEN')) { Get-Override -Verb 'RETROPEN' } else { '150 Opening BINARY mode data connection' }
                        $dialsFirst = $DialBeforeOpening -and $null -ne $activeEndPoint
                        if (-not $dialsFirst) { Send-Reply -Stream $stream -Reply $opening }
                        $dataClient, $dataStream = Open-DataConnection -Verb $verb -ActiveEndPoint $activeEndPoint -Protect $protectData
                        if ($dialsFirst) { [System.Threading.Thread]::Sleep(200); Send-Reply -Stream $stream -Reply $opening }
                        try {
                            $start = [int] [Math]::Max(0, [Math]::Min($restOffset, $DataBytes.Length))
                            $dataStream.Write($DataBytes, $start, $DataBytes.Length - $start)
                            $dataStream.Flush()
                            # Stall the download midway, as a server that stops sending does (BL-512).
                            if ($DataHoldMilliseconds -gt 0) { [System.Threading.Thread]::Sleep($DataHoldMilliseconds) }
                            # A TLS data connection ends with close_notify, so curl reads a clean end.
                            if (-not $DataKeepOpen -and $dataStream -is [System.Net.Security.SslStream]) { $dataStream.ShutdownAsync().Wait() }
                        } catch [System.IO.IOException] {
                            # curl closed the data connection early, as it does once a range is read.
                        } finally {
                            if ($DataReset) { $dataClient.Client.LingerState = New-Object System.Net.Sockets.LingerOption($true, 0); $dataClient.Client.Close() }
                            if ($DataKeepOpen) { $keptOpen.Add($dataStream); $keptOpen.Add($dataClient) } else { $dataClient.Close() }
                        }
                        $done = if ($Overrides.ContainsKey('RETRDONE')) { Get-Override -Verb 'RETRDONE' } else { '226 Transfer complete' }
                        Send-Reply -Stream $stream -Reply $done
                    }
                    { $_ -eq 'STOR' -or $_ -eq 'APPE' } {
                        Send-Reply -Stream $stream -Reply '150 Opening BINARY mode data connection'
                        $dataClient, $dataStream = Open-DataConnection -Verb $verb -ActiveEndPoint $activeEndPoint -Protect $protectData
                        $uploaded = New-Object System.IO.MemoryStream
                        try {
                            $dataStream.ReadTimeout = 5000
                            $dataStream.CopyTo($uploaded)
                        } catch [System.IO.IOException] {
                            # Five seconds without a byte, or a reset: keep what arrived.
                        } finally {
                            if ($DataKeepOpen) { $keptOpen.Add($dataStream); $keptOpen.Add($dataClient) } else { $dataClient.Close() }
                        }
                        [byte[]] $uploadedBytes = $uploaded.ToArray()
                        $UploadedData.Write($uploadedBytes, 0, $uploadedBytes.Length)
                        [void] $Transcript.Append("= $($uploadedBytes.Length) bytes received on the data connection: $($latin1.GetString($uploadedBytes))`r`n")
                        $done = if ($Overrides.ContainsKey('STORDONE')) { Get-Override -Verb 'STORDONE' } else { '226 Transfer complete' }
                        Send-Reply -Stream $stream -Reply $done
                    }
                    'QUIT' { Send-Reply -Stream $stream -Reply '221 Bye'; break }
                    default { Send-Reply -Stream $stream -Reply '502 Command not implemented' }
                }
                if ($verb -eq 'QUIT') { break }
            }
        } catch [System.IO.IOException] {
            # curl closed the control connection mid-reply; what arrived is still recorded.
        } finally {
            $client.Close()
        }
    } finally {
        foreach ($kept in $keptOpen) { $kept.Dispose() }
        $dataListener.Stop()
    }
    return , @(, $received.ToArray())
}

# The -Smtp server: one connection, answered a line at a time, reading the message body
# after DATA up to its lone "." line. It returns every byte curl sent, as one array, and
# writes the two-way transcript into $Transcript (BL-529).
$serveSmtpSession = {
    param($Listener, [hashtable] $Overrides, [System.Text.StringBuilder] $Transcript, $TlsCertificate, [bool] $ImplicitTls, [int] $IdleMilliseconds, [string] $SessionHelpers)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    . ([scriptblock]::Create($SessionHelpers))
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $received = New-Object System.IO.MemoryStream

    function Send-Reply {
        param($Stream, [string] $Reply)
        $bytes = $latin1.GetBytes($Reply + "`r`n")
        $Stream.Write($bytes, 0, $bytes.Length)
        $Stream.Flush()
        foreach ($line in ($Reply -split "`r`n")) { [void] $Transcript.Append("< $line`r`n") }
    }

    # One line from curl, recorded, without its line ending; $null once curl hangs up or
    # stays silent for IdleMilliseconds.
    function Read-Line {
        param($Stream)
        $line = New-Object System.IO.MemoryStream
        while ($true) {
            try {
                $next = $Stream.ReadByte()
            } catch [System.IO.IOException] {
                return $null
            }
            if ($next -lt 0) { return $null }
            $received.WriteByte([byte] $next)
            $line.WriteByte([byte] $next)
            if ($next -eq 10) { break }
        }
        $text = $latin1.GetString($line.ToArray()).TrimEnd("`r", "`n")
        [void] $Transcript.Append("> $text`r`n")
        return $text
    }

    function Get-EhloReply {
        param([bool] $Secure)
        $capabilities = @('250-localhost', '250-AUTH PLAIN LOGIN CRAM-MD5')
        # RFC 3207: STARTTLS is not offered again once the session is TLS.
        if (-not $Secure) { $capabilities += '250-STARTTLS' }
        $capabilities += @('250-SIZE 1000000', '250-8BITMIME', '250 SMTPUTF8')
        return $capabilities -join "`r`n"
    }

    # The 334 continuations each mechanism needs before 235; $false once curl hangs up.
    function Complete-Authentication {
        param($Stream, [string] $Argument)
        $mechanism = ($Argument -split ' ', 2)[0].ToUpperInvariant()
        $hasInitialResponse = $Argument.Contains(' ')
        $challenges = switch ($mechanism) {
            'PLAIN' { if ($hasInitialResponse) { @() } else { @('334 ') } }
            'LOGIN' { if ($hasInitialResponse) { @('334 UGFzc3dvcmQ6') } else { @('334 VXNlcm5hbWU6', '334 UGFzc3dvcmQ6') } }
            'CRAM-MD5' { @('334 ' + [Convert]::ToBase64String($latin1.GetBytes('<1896.697170952@localhost>'))) }
            'DIGEST-MD5' {
                @(
                    ('334 ' + [Convert]::ToBase64String($latin1.GetBytes('realm="localhost",nonce="OA6MG9tEQGm2hh",qop="auth",algorithm=md5-sess,charset=utf-8'))),
                    ('334 ' + [Convert]::ToBase64String($latin1.GetBytes('rspauth=ea40f60335c427b5527b84dbabcdfffd'))))
            }
            default { @() }
        }
        foreach ($challenge in $challenges) {
            Send-Reply -Stream $Stream -Reply $challenge
            if ($null -eq (Read-Line -Stream $Stream)) { return $false }
        }
        Send-Reply -Stream $Stream -Reply '235 Authentication successful'
        return $true
    }

    # The body after DATA's 354, up to and including the lone "." line, then the reply.
    function Receive-MessageBody {
        param($Stream)
        while ($true) {
            $bodyLine = Read-Line -Stream $Stream
            if ($null -eq $bodyLine) { return $false }
            if ($bodyLine -ceq '.') { break }
        }
        $done = if ($Overrides.ContainsKey('DATADONE')) { Get-Override -Verb 'DATADONE' } else { '250 OK message accepted' }
        Send-Reply -Stream $Stream -Reply $done
        return $true
    }

    function Start-Tls {
        param($Stream)
        $secure = Wrap-Tls -Stream $Stream
        $secure.ReadTimeout = $IdleMilliseconds
        [void] $Transcript.Append("= TLS handshake completed on the control connection`r`n")
        return $secure
    }

    try {
        $client = $Listener.AcceptTcpClient()
    } catch {
        return , @(, $received.ToArray())
    }
    try {
        $stream = $client.GetStream()
        $secure = $ImplicitTls
        if ($ImplicitTls) { $stream = Wrap-Tls -Stream $stream }
        $stream.ReadTimeout = $IdleMilliseconds
        $greeting = if ($Overrides.ContainsKey('GREETING')) { Get-Override -Verb 'GREETING' } else { '220 localhost ESMTP' }
        Send-Reply -Stream $stream -Reply $greeting
        while ($true) {
            $command = Read-Line -Stream $stream
            if ($null -eq $command) { break }  # SmtpIdleMilliseconds without a byte, or curl hung up.
            $verb = ($command -split ' ', 2)[0].ToUpperInvariant()
            $argument = if ($command.Contains(' ')) { ($command -split ' ', 2)[1] } else { '' }
            if ($Overrides.ContainsKey($verb)) {
                $override = Get-Override -Verb $verb
                if ($override -ceq 'CLOSE') { break }  # Hang up instead of replying.
                Send-Reply -Stream $stream -Reply $override
                if ($verb -eq 'QUIT') { break }
                if ($verb -eq 'DATA' -and $override.StartsWith('354') -and -not (Receive-MessageBody -Stream $stream)) { break }
                if ($verb -eq 'STARTTLS' -and $override.StartsWith('220')) {
                    $stream = Start-Tls -Stream $stream
                    $secure = $true
                }
                continue
            }
            $continue = $true
            switch ($verb) {
                'EHLO' { Send-Reply -Stream $stream -Reply (Get-EhloReply -Secure $secure) }
                'HELO' { Send-Reply -Stream $stream -Reply '250 localhost' }
                'STARTTLS' {
                    Send-Reply -Stream $stream -Reply '220 Ready to start TLS'
                    $stream = Start-Tls -Stream $stream
                    $secure = $true
                }
                'AUTH' { $continue = Complete-Authentication -Stream $stream -Argument $argument }
                'MAIL' { Send-Reply -Stream $stream -Reply '250 OK' }
                'RCPT' { Send-Reply -Stream $stream -Reply '250 OK' }
                'DATA' {
                    Send-Reply -Stream $stream -Reply '354 End data with <CR><LF>.<CR><LF>'
                    $continue = Receive-MessageBody -Stream $stream
                }
                'VRFY' { Send-Reply -Stream $stream -Reply '250 Recorder <recorder@localhost>' }
                'EXPN' { Send-Reply -Stream $stream -Reply '250 Recorder <recorder@localhost>' }
                'HELP' { Send-Reply -Stream $stream -Reply '214 EHLO HELO STARTTLS AUTH MAIL RCPT DATA VRFY EXPN HELP NOOP RSET QUIT' }
                'NOOP' { Send-Reply -Stream $stream -Reply '250 OK' }
                'RSET' { Send-Reply -Stream $stream -Reply '250 OK' }
                'QUIT' { Send-Reply -Stream $stream -Reply '221 Bye'; $continue = $false }
                default { Send-Reply -Stream $stream -Reply '502 Command not implemented' }
            }
            if (-not $continue) { break }
        }
    } catch [System.IO.IOException] {
        # curl closed the connection mid-reply; what arrived is still recorded.
    } finally {
        $client.Close()
    }
    return , @(, $received.ToArray())
}

# The -Imap server: one connection, answered a tagged command at a time, with literals
# ({n}) read from curl after a "+" continuation and FETCH bodies sent as literals. It
# returns every byte curl sent, as one array, and writes the two-way transcript into
# $Transcript (BL-531).
$serveImapSession = {
    param($Listener, [hashtable] $Overrides, [byte[]] $MessageBytes, [System.Text.StringBuilder] $Transcript, $TlsCertificate, [bool] $ImplicitTls, [int] $IdleMilliseconds, [string] $SessionHelpers)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    . ([scriptblock]::Create($SessionHelpers))
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $received = New-Object System.IO.MemoryStream

    function Send-Reply {
        param($Stream, [string] $Reply)
        $bytes = $latin1.GetBytes($Reply + "`r`n")
        $Stream.Write($bytes, 0, $bytes.Length)
        $Stream.Flush()
        foreach ($line in ($Reply -split "`r`n")) { [void] $Transcript.Append("< $line`r`n") }
    }

    # One line from curl, recorded, without its line ending; $null once curl hangs up or
    # stays silent for IdleMilliseconds.
    function Read-Line {
        param($Stream)
        $line = New-Object System.IO.MemoryStream
        while ($true) {
            try {
                $next = $Stream.ReadByte()
            } catch [System.IO.IOException] {
                return $null
            }
            if ($next -lt 0) { return $null }
            $received.WriteByte([byte] $next)
            $line.WriteByte([byte] $next)
            if ($next -eq 10) { break }
        }
        $text = $latin1.GetString($line.ToArray()).TrimEnd("`r", "`n")
        [void] $Transcript.Append("> $text`r`n")
        return $text
    }

    # One command from curl: a line and, while it ends in a literal {n} (RFC 3501 4.3),
    # the "+" continuation (none for a non-synchronizing {n+}), the n literal bytes and
    # the line that follows them. Returns the first line; $null once curl hangs up.
    function Read-Command {
        param($Stream)
        $first = Read-Line -Stream $Stream
        $line = $first
        while ($null -ne $line -and $line -match '\{(\d+)(\+?)\}$') {
            $length = [int] $Matches[1]
            if ($Matches[2] -ne '+') { Send-Reply -Stream $Stream -Reply '+ Ready for literal data' }
            $literal = New-Object byte[] $length
            $read = 0
            while ($read -lt $length) {
                try {
                    $count = $Stream.Read($literal, $read, $length - $read)
                } catch [System.IO.IOException] {
                    return $null
                }
                if ($count -le 0) { return $null }
                $read += $count
            }
            $received.Write($literal, 0, $length)
            $literalText = $latin1.GetString($literal)
            # A literal ending in CRLF adds no empty line of its own to the transcript.
            if ($literalText.EndsWith("`r`n")) { $literalText = $literalText.Substring(0, $literalText.Length - 2) }
            foreach ($literalLine in ($literalText -split "`r`n")) { [void] $Transcript.Append("> $literalLine`r`n") }
            $line = Read-Line -Stream $Stream
        }
        if ($null -eq $line) { return $null }
        return $first
    }

    # A reply for the command tagged $Tag: every line but the last sent as given, the
    # last with the tag in front.
    function Send-Tagged {
        param($Stream, [string] $Tag, [string] $Reply)
        $lines = @($Reply -split "`r`n")
        $lines[$lines.Count - 1] = "$Tag " + $lines[$lines.Count - 1]
        Send-Reply -Stream $Stream -Reply ($lines -join "`r`n")
    }

    function Get-CapabilityLine {
        param([bool] $Secure)
        # RFC 3501 6.2.1: STARTTLS is not offered again once the session is TLS.
        if ($Secure) { return '* CAPABILITY IMAP4rev1 AUTH=PLAIN AUTH=LOGIN' }
        return '* CAPABILITY IMAP4rev1 STARTTLS AUTH=PLAIN AUTH=LOGIN'
    }

    # The "+" continuations each mechanism needs before OK; $false once curl hangs up.
    function Complete-Authentication {
        param($Stream, [string] $Tag, [string] $Argument)
        $words = @($Argument -split ' ')
        $mechanism = $words[0].ToUpperInvariant()
        $hasInitialResponse = $words.Count -gt 1
        $challenges = switch ($mechanism) {
            'PLAIN' { if ($hasInitialResponse) { @() } else { @('+ ') } }
            'LOGIN' { if ($hasInitialResponse) { @('+ UGFzc3dvcmQ6') } else { @('+ VXNlcm5hbWU6', '+ UGFzc3dvcmQ6') } }
            default { @() }
        }
        foreach ($challenge in $challenges) {
            Send-Reply -Stream $Stream -Reply $challenge
            if ($null -eq (Read-Line -Stream $Stream)) { return $false }
        }
        Send-Tagged -Stream $Stream -Tag $Tag -Reply 'OK Authenticated'
        return $true
    }

    # The untagged FETCH response carrying the message as a literal, then the OK.
    function Send-FetchReply {
        param($Stream, [string] $Tag, [string] $Verb, [string] $Argument)
        $fields = @($Argument -split ' ', 2)
        $sequence = ($fields[0] -split '[:,]')[0]
        if ($sequence -notmatch '^\d+$') { $sequence = '1' }
        $item = if ($fields.Count -gt 1) { $fields[1].Trim('(', ')') } else { 'BODY[]' }
        $uid = if ($Verb -eq 'UID FETCH') { "UID $sequence " } else { '' }
        $message = $latin1.GetString($MessageBytes)
        Send-Reply -Stream $Stream -Reply "* $sequence FETCH ($uid$item {$($MessageBytes.Length)}`r`n$message)"
        Send-Tagged -Stream $Stream -Tag $Tag -Reply 'OK FETCH completed'
    }

    function Start-Tls {
        param($Stream)
        $secure = Wrap-Tls -Stream $Stream
        $secure.ReadTimeout = $IdleMilliseconds
        [void] $Transcript.Append("= TLS handshake completed on the control connection`r`n")
        return $secure
    }

    try {
        $client = $Listener.AcceptTcpClient()
    } catch {
        return , @(, $received.ToArray())
    }
    try {
        $stream = $client.GetStream()
        $secure = $ImplicitTls
        if ($ImplicitTls) { $stream = Wrap-Tls -Stream $stream }
        $stream.ReadTimeout = $IdleMilliseconds
        $greeting = if ($Overrides.ContainsKey('GREETING')) { Get-Override -Verb 'GREETING' } else { '* OK [CAPABILITY IMAP4rev1 STARTTLS AUTH=PLAIN AUTH=LOGIN] ready' }
        Send-Reply -Stream $stream -Reply $greeting
        while ($true) {
            $command = Read-Command -Stream $stream
            if ($null -eq $command) { break }  # ImapIdleMilliseconds without a byte, or curl hung up.
            $words = @($command -split ' ', 3)
            $tag = $words[0]
            $verb = if ($words.Count -gt 1) { $words[1].ToUpperInvariant() } else { '' }
            $argument = if ($words.Count -gt 2) { $words[2] } else { '' }
            if ($verb -eq 'UID' -and $argument -ne '') {
                $uidWords = @($argument -split ' ', 2)
                $verb = 'UID ' + $uidWords[0].ToUpperInvariant()
                $argument = if ($uidWords.Count -gt 1) { $uidWords[1] } else { '' }
            }
            if ($Overrides.ContainsKey($verb)) {
                $override = Get-Override -Verb $verb
                if ($override -ceq 'CLOSE') { break }  # Hang up instead of replying.
                Send-Tagged -Stream $stream -Tag $tag -Reply $override
                if ($verb -eq 'LOGOUT') { break }
                if ($verb -eq 'STARTTLS' -and ($override -split "`r`n")[-1].StartsWith('OK')) {
                    $stream = Start-Tls -Stream $stream
                    $secure = $true
                }
                continue
            }
            $continue = $true
            switch ($verb) {
                'CAPABILITY' { Send-Tagged -Stream $stream -Tag $tag -Reply ((Get-CapabilityLine -Secure $secure) + "`r`nOK CAPABILITY completed") }
                'STARTTLS' {
                    Send-Tagged -Stream $stream -Tag $tag -Reply 'OK Begin TLS negotiation now'
                    $stream = Start-Tls -Stream $stream
                    $secure = $true
                }
                'LOGIN' { Send-Tagged -Stream $stream -Tag $tag -Reply 'OK LOGIN completed' }
                'AUTHENTICATE' { $continue = Complete-Authentication -Stream $stream -Tag $tag -Argument $argument }
                'SELECT' { Send-Tagged -Stream $stream -Tag $tag -Reply "* FLAGS (\Answered \Flagged \Deleted \Seen \Draft)`r`n* 2 EXISTS`r`n* 0 RECENT`r`n* OK [UIDVALIDITY 1] UIDs valid`r`n* OK [UIDNEXT 3] Predicted next UID`r`nOK [READ-WRITE] SELECT completed" }
                'EXAMINE' { Send-Tagged -Stream $stream -Tag $tag -Reply "* FLAGS (\Answered \Flagged \Deleted \Seen \Draft)`r`n* 2 EXISTS`r`n* 0 RECENT`r`n* OK [UIDVALIDITY 1] UIDs valid`r`n* OK [UIDNEXT 3] Predicted next UID`r`nOK [READ-ONLY] EXAMINE completed" }
                'FETCH' { Send-FetchReply -Stream $stream -Tag $tag -Verb $verb -Argument $argument }
                'UID FETCH' { Send-FetchReply -Stream $stream -Tag $tag -Verb $verb -Argument $argument }
                'LIST' { Send-Tagged -Stream $stream -Tag $tag -Reply "* LIST (\HasNoChildren) `"/`" INBOX`r`n* LIST (\HasNoChildren) `"/`" Sent`r`nOK LIST completed" }
                'SEARCH' { Send-Tagged -Stream $stream -Tag $tag -Reply "* SEARCH 1 2`r`nOK SEARCH completed" }
                'UID SEARCH' { Send-Tagged -Stream $stream -Tag $tag -Reply "* SEARCH 1 2`r`nOK SEARCH completed" }
                'APPEND' { Send-Tagged -Stream $stream -Tag $tag -Reply 'OK APPEND completed' }
                'NOOP' { Send-Tagged -Stream $stream -Tag $tag -Reply 'OK NOOP completed' }
                'LOGOUT' { Send-Tagged -Stream $stream -Tag $tag -Reply "* BYE Logging out`r`nOK LOGOUT completed"; $continue = $false }
                default { Send-Tagged -Stream $stream -Tag $tag -Reply 'BAD Command not recognized' }
            }
            if (-not $continue) { break }
        }
    } catch [System.IO.IOException] {
        # curl closed the connection mid-reply; what arrived is still recorded.
    } finally {
        $client.Close()
    }
    return , @(, $received.ToArray())
}

# The -Pop3 server: one connection, answered a line at a time, with multi-line replies
# ended by a lone "." and dot-stuffed. It returns every byte curl sent, as one array, and
# writes the two-way transcript into $Transcript (BL-530).
$servePop3Session = {
    param($Listener, [hashtable] $Overrides, [byte[]] $MessageBytes, [System.Text.StringBuilder] $Transcript, $TlsCertificate, [bool] $ImplicitTls, [int] $IdleMilliseconds, [string] $SessionHelpers)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    . ([scriptblock]::Create($SessionHelpers))
    $latin1 = [System.Text.Encoding]::GetEncoding(28591)
    $received = New-Object System.IO.MemoryStream
    $messageSize = $MessageBytes.Length

    function Send-Reply {
        param($Stream, [string] $Reply)
        $bytes = $latin1.GetBytes($Reply + "`r`n")
        $Stream.Write($bytes, 0, $bytes.Length)
        $Stream.Flush()
        foreach ($line in ($Reply -split "`r`n")) { [void] $Transcript.Append("< $line`r`n") }
    }

    # One line from curl, recorded, without its line ending; $null once curl hangs up or
    # stays silent for IdleMilliseconds.
    function Read-Line {
        param($Stream)
        $line = New-Object System.IO.MemoryStream
        while ($true) {
            try {
                $next = $Stream.ReadByte()
            } catch [System.IO.IOException] {
                return $null
            }
            if ($next -lt 0) { return $null }
            $received.WriteByte([byte] $next)
            $line.WriteByte([byte] $next)
            if ($next -eq 10) { break }
        }
        $text = $latin1.GetString($line.ToArray()).TrimEnd("`r", "`n")
        [void] $Transcript.Append("> $text`r`n")
        return $text
    }

    # A multi-line reply (RFC 1939 3): the status line, each content line with a leading
    # "." doubled, then the lone "." that ends it.
    function Send-MultiLine {
        param($Stream, [string] $Status, [string[]] $Lines)
        $stuffed = @($Lines | ForEach-Object { if ($_.StartsWith('.')) { '.' + $_ } else { $_ } })
        Send-Reply -Stream $Stream -Reply ((@($Status) + $stuffed + '.') -join "`r`n")
    }

    # Pop3Message as lines, without the line ending of its last one.
    function Get-MessageLines {
        $text = $latin1.GetString($MessageBytes)
        if ($text.EndsWith("`r`n")) { $text = $text.Substring(0, $text.Length - 2) }
        if ($text.Length -eq 0) { return , @() }
        return , @($text -split "`r`n")
    }

    # TOP's lines: the headers, the blank line and the first $BodyLines body lines.
    function Get-TopLines {
        param([int] $BodyLines)
        $lines = Get-MessageLines
        $blank = [array]::IndexOf($lines, '')
        if ($blank -lt 0) { return , $lines }
        $last = [Math]::Min($lines.Count - 1, $blank + $BodyLines)
        return , @($lines[0..$last])
    }

    function Get-CapabilityLines {
        param([bool] $Secure)
        # RFC 2595 4: STLS is not offered again once the session is TLS.
        if ($Secure) { return , @('USER', 'SASL PLAIN LOGIN', 'TOP', 'UIDL') }
        return , @('USER', 'SASL PLAIN LOGIN', 'STLS', 'TOP', 'UIDL')
    }

    # The "+" continuations each mechanism needs before +OK; $false once curl hangs up.
    function Complete-Authentication {
        param($Stream, [string] $Argument)
        $words = @($Argument -split ' ')
        $mechanism = $words[0].ToUpperInvariant()
        $hasInitialResponse = $words.Count -gt 1
        $challenges = switch ($mechanism) {
            'PLAIN' { if ($hasInitialResponse) { @() } else { @('+ ') } }
            'LOGIN' { if ($hasInitialResponse) { @('+ UGFzc3dvcmQ6') } else { @('+ VXNlcm5hbWU6', '+ UGFzc3dvcmQ6') } }
            default { @() }
        }
        foreach ($challenge in $challenges) {
            Send-Reply -Stream $Stream -Reply $challenge
            if ($null -eq (Read-Line -Stream $Stream)) { return $false }
        }
        Send-Reply -Stream $Stream -Reply '+OK Authenticated'
        return $true
    }

    function Start-Tls {
        param($Stream)
        $secure = Wrap-Tls -Stream $Stream
        $secure.ReadTimeout = $IdleMilliseconds
        [void] $Transcript.Append("= TLS handshake completed on the control connection`r`n")
        return $secure
    }

    try {
        $client = $Listener.AcceptTcpClient()
    } catch {
        return , @(, $received.ToArray())
    }
    try {
        $stream = $client.GetStream()
        $secure = $ImplicitTls
        if ($ImplicitTls) { $stream = Wrap-Tls -Stream $stream }
        $stream.ReadTimeout = $IdleMilliseconds
        $greeting = if ($Overrides.ContainsKey('GREETING')) { Get-Override -Verb 'GREETING' } else { '+OK POP3 ready <1896.697170952@localhost>' }
        Send-Reply -Stream $stream -Reply $greeting
        while ($true) {
            $command = Read-Line -Stream $stream
            if ($null -eq $command) { break }  # Pop3IdleMilliseconds without a byte, or curl hung up.
            $verb = ($command -split ' ', 2)[0].ToUpperInvariant()
            $argument = if ($command.Contains(' ')) { ($command -split ' ', 2)[1] } else { '' }
            $arguments = @($argument -split ' ' | Where-Object { $_ -ne '' })
            if ($Overrides.ContainsKey($verb)) {
                $override = Get-Override -Verb $verb
                if ($override -ceq 'CLOSE') { break }  # Hang up instead of replying.
                Send-Reply -Stream $stream -Reply $override
                if ($verb -eq 'QUIT') { break }
                if ($verb -eq 'STLS' -and $override.StartsWith('+OK')) {
                    $stream = Start-Tls -Stream $stream
                    $secure = $true
                }
                continue
            }
            $continue = $true
            switch ($verb) {
                'CAPA' { Send-MultiLine -Stream $stream -Status '+OK Capability list follows' -Lines (Get-CapabilityLines -Secure $secure) }
                'STLS' {
                    Send-Reply -Stream $stream -Reply '+OK Begin TLS negotiation'
                    $stream = Start-Tls -Stream $stream
                    $secure = $true
                }
                'USER' { Send-Reply -Stream $stream -Reply '+OK User accepted' }
                'PASS' { Send-Reply -Stream $stream -Reply '+OK Logged in' }
                'APOP' { Send-Reply -Stream $stream -Reply '+OK Logged in' }
                'AUTH' {
                    if ($arguments.Count -eq 0) {
                        Send-MultiLine -Stream $stream -Status '+OK SASL mechanisms follow' -Lines @('PLAIN', 'LOGIN')
                    } else {
                        $continue = Complete-Authentication -Stream $stream -Argument $argument
                    }
                }
                'STAT' { Send-Reply -Stream $stream -Reply "+OK 2 $(2 * $messageSize)" }
                'LIST' {
                    if ($arguments.Count -gt 0) {
                        Send-Reply -Stream $stream -Reply "+OK $($arguments[0]) $messageSize"
                    } else {
                        Send-MultiLine -Stream $stream -Status "+OK 2 messages ($(2 * $messageSize) octets)" -Lines @("1 $messageSize", "2 $messageSize")
                    }
                }
                'RETR' { Send-MultiLine -Stream $stream -Status "+OK $messageSize octets" -Lines (Get-MessageLines) }
                'TOP' {
                    $bodyLines = 0
                    if ($arguments.Count -gt 1) { [void] [int]::TryParse($arguments[1], [ref] $bodyLines) }
                    Send-MultiLine -Stream $stream -Status '+OK Top of message follows' -Lines (Get-TopLines -BodyLines $bodyLines)
                }
                'UIDL' {
                    if ($arguments.Count -gt 0) {
                        Send-Reply -Stream $stream -Reply "+OK $($arguments[0]) uid-$($arguments[0])"
                    } else {
                        Send-MultiLine -Stream $stream -Status '+OK Unique-ID listing follows' -Lines @('1 uid-1', '2 uid-2')
                    }
                }
                'DELE' { Send-Reply -Stream $stream -Reply '+OK Message deleted' }
                'RSET' { Send-Reply -Stream $stream -Reply '+OK' }
                'NOOP' { Send-Reply -Stream $stream -Reply '+OK' }
                'QUIT' { Send-Reply -Stream $stream -Reply '+OK Bye'; $continue = $false }
                default { Send-Reply -Stream $stream -Reply '-ERR Command not recognized' }
            }
            if (-not $continue) { break }
        }
    } catch [System.IO.IOException] {
        # curl closed the connection mid-reply; what arrived is still recorded.
    } finally {
        $client.Close()
    }
    return , @(, $received.ToArray())
}

# The -Script server: one connection, served by the steps of a script, for binary
# request-reply protocols such as LDAP's BER messages (BL-532). It returns every byte curl
# sent, as one array, and writes a hex transcript of both directions into $Transcript.
$serveScriptedSession = {
    param($Listener, [object[]] $Steps, [System.Text.StringBuilder] $Transcript, $TlsCertificate, [bool] $ImplicitTls, [int] $IdleMilliseconds, [int] $GapMilliseconds, [string] $SessionHelpers)

    Set-StrictMode -Version Latest
    $ErrorActionPreference = 'Stop'
    . ([scriptblock]::Create($SessionHelpers))
    $received = New-Object System.IO.MemoryStream
    $unconsumed = New-Object System.Collections.Generic.List[byte]
    $buffer = New-Object byte[] 65536
    # A read that timed out stays pending, so the next wait picks up its bytes instead of
    # starting a second read on the same stream.
    $reader = @{ Pending = $null }

    function ConvertTo-Hex {
        param([byte[]] $Bytes)
        return ([System.BitConverter]::ToString($Bytes) -replace '-', ' ').ToLowerInvariant()
    }

    # Waits up to TimeoutMilliseconds for bytes from curl, records them and appends them
    # to $unconsumed. Returns how many arrived, 0 when curl closed its end, -1 on timeout.
    function Receive-Bytes {
        param($Stream, [int] $TimeoutMilliseconds)
        if ($null -eq $reader.Pending) { $reader.Pending = $Stream.ReadAsync($buffer, 0, $buffer.Length) }
        try {
            if (-not $reader.Pending.Wait($TimeoutMilliseconds)) { return -1 }
            $count = $reader.Pending.Result
        } catch [System.AggregateException] {
            $count = 0  # The connection was reset: the same as curl closing its end.
        }
        $reader.Pending = $null
        if ($count -gt 0) {
            $received.Write($buffer, 0, $count)
            for ($index = 0; $index -lt $count; $index++) { $unconsumed.Add($buffer[$index]) }
        }
        return $count
    }

    # The length of the whole BER element at the start of $unconsumed (X.690 8.1), or -1
    # while its identifier and length octets have not all arrived. An indefinite length,
    # which LDAP forbids, is refused.
    function Get-BerElementLength {
        $index = 1
        if ($unconsumed.Count -lt 1) { return -1 }
        if (($unconsumed[0] -band 0x1F) -eq 0x1F) {
            while ($index -lt $unconsumed.Count -and ($unconsumed[$index] -band 0x80) -ne 0) { $index++ }
            $index++
        }
        if ($unconsumed.Count -le $index) { return -1 }
        $first = [int] $unconsumed[$index]
        if ($first -lt 0x80) { return $index + 1 + $first }
        $octets = $first -band 0x7F
        if ($octets -eq 0) { throw 'The read ber step met an indefinite length, which it does not support.' }
        if ($unconsumed.Count -le $index + $octets) { return -1 }
        [long] $length = 0
        for ($offset = 1; $offset -le $octets; $offset++) { $length = $length * 256 + $unconsumed[$index + $offset] }
        return $index + 1 + $octets + $length
    }

    # Runs one read step. Returns $true to go on, $false when the session has ended.
    function Invoke-ReadStep {
        param($Stream, $Step)
        $wanted = -1
        while ($true) {
            if ($Step.Framing -eq 'ber') { $wanted = Get-BerElementLength } elseif ($Step.Framing -eq 'count') { $wanted = $Step.ByteCount }
            if ($Step.Framing -eq 'gap') {
                $timeout = if ($unconsumed.Count -eq 0) { $IdleMilliseconds } else { $GapMilliseconds }
            } elseif ($wanted -ge 0 -and $unconsumed.Count -ge $wanted) {
                break
            } else {
                $timeout = $IdleMilliseconds
            }
            $arrived = Receive-Bytes -Stream $Stream -TimeoutMilliseconds $timeout
            if ($arrived -gt 0) { continue }
            if ($Step.Framing -eq 'gap' -and $arrived -lt 0 -and $unconsumed.Count -gt 0) { break }
            if ($unconsumed.Count -gt 0) { [void] $Transcript.Append("> $(ConvertTo-Hex -Bytes $unconsumed.ToArray())`r`n") }
            $expected = if ($wanted -ge 0) { " of the $wanted expected" } else { '' }
            if ($arrived -lt 0) {
                [void] $Transcript.Append("= $($Step.Text) timed out after $IdleMilliseconds ms with $($unconsumed.Count) bytes$expected; session ended`r`n")
            } else {
                [void] $Transcript.Append("= curl closed the connection during $($Step.Text) with $($unconsumed.Count) bytes$expected; session ended`r`n")
            }
            return $false
        }
        if ($wanted -lt 0) { $wanted = $unconsumed.Count }
        $message = $unconsumed.GetRange(0, $wanted).ToArray()
        $unconsumed.RemoveRange(0, $wanted)
        [void] $Transcript.Append("> $(ConvertTo-Hex -Bytes $message)`r`n")
        return $true
    }

    # WinLDAP opens two connections at once and writes on only one of them, so when the
    # script starts with a read, every connection curl opens is accepted and the session
    # is served on the first that has bytes waiting; the others are held open until it ends.
    # With -Tls, a connection that completes or fails its handshake and then closes without
    # sending a byte inside TLS is skipped, so the session is served on the next one: curl's
    # Windows build opens ldaps:// itself, closes it, and WinLDAP speaks on a second TLS
    # connection of its own (BL-4044).
    function Select-SpokenConnection {
        param([System.Collections.Generic.List[object]] $Accepted, [System.Collections.Generic.List[object]] $Skipped)
        $clock = [System.Diagnostics.Stopwatch]::StartNew()
        while ($clock.ElapsedMilliseconds -lt $IdleMilliseconds) {
            # curl can exit without writing on any connection, as the Windows build does for
            # an LDAP URL it refuses after connecting (BL-587); the listener is then stopped.
            try {
                while ($Listener.Pending()) { $Accepted.Add($Listener.AcceptTcpClient()) }
            } catch [System.InvalidOperationException] {
                return $null
            }
            foreach ($candidate in $Accepted) {
                if (-not $Skipped.Contains($candidate) -and $candidate.Client.Available -gt 0) { return $candidate }
            }
            Start-Sleep -Milliseconds 10
        }
        return $null
    }

    $accepted = New-Object System.Collections.Generic.List[object]
    try {
        $accepted.Add($Listener.AcceptTcpClient())
    } catch {
        return , @(, $received.ToArray())
    }
    try {
        $client = $accepted[0]
        $stream = $null
        if ($Steps.Count -gt 0 -and $Steps[0].Kind -eq 'read') {
            $skipped = New-Object System.Collections.Generic.List[object]
            # With -Tls, each connection that says something is handshaken and then read
            # inside TLS; the session goes to the first whose TLS read brings bytes.
            $secured = New-Object System.Collections.Generic.List[object]
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            while ($null -eq $stream) {
                $client = Select-SpokenConnection -Accepted $accepted -Skipped $skipped
                if ($null -eq $client -and $secured.Count -eq 0) {
                    [void] $Transcript.Append("= $($Steps[0].Text) timed out after $IdleMilliseconds ms with 0 bytes; session ended`r`n")
                    return , @(, $received.ToArray())
                }
                if (-not $ImplicitTls) { $stream = $client.GetStream(); break }
                if ($null -ne $client) {
                    [void] $skipped.Add($client)
                    $connectionNumber = $accepted.IndexOf($client) + 1
                    try {
                        $secure = Wrap-Tls -Stream $client.GetStream()
                        [void] $Transcript.Append("= TLS handshake completed on connection $connectionNumber`r`n")
                        $candidateBuffer = New-Object byte[] 65536
                        $secured.Add([pscustomobject] @{ Client = $client; Stream = $secure; Buffer = $candidateBuffer; Read = $secure.ReadAsync($candidateBuffer, 0, $candidateBuffer.Length); Number = $connectionNumber })
                    } catch {
                        [void] $Transcript.Append("= TLS handshake on connection $connectionNumber failed: $($_.Exception.GetBaseException().Message)`r`n")
                    }
                }
                foreach ($candidate in $secured.ToArray()) {
                    if (-not $candidate.Read.IsCompleted) { continue }
                    $count = if ($candidate.Read.IsFaulted) { 0 } else { $candidate.Read.Result }
                    if ($count -gt 0) {
                        $client = $candidate.Client
                        $stream = $candidate.Stream
                        [byte[]] $chosenBytes = $candidate.Buffer
                        $received.Write($chosenBytes, 0, [int] $count)
                        for ($index = 0; $index -lt $count; $index++) { $unconsumed.Add($chosenBytes[$index]) }
                        break
                    }
                    [void] $Transcript.Append("= curl closed connection $($candidate.Number) without sending inside TLS`r`n")
                    [void] $secured.Remove($candidate)
                }
                if ($null -eq $stream -and $clock.ElapsedMilliseconds -ge $IdleMilliseconds * 6) {
                    [void] $Transcript.Append("= $($Steps[0].Text) timed out with 0 bytes inside TLS; session ended`r`n")
                    return , @(, $received.ToArray())
                }
            }
            if ($accepted.Count -gt 1) { [void] $Transcript.Append("= curl opened $($accepted.Count) connections; the session is served on the first to send`r`n") }
        }
        if ($null -eq $stream) { $stream = $client.GetStream() }
        if ($ImplicitTls -and $stream -isnot [System.Net.Security.SslStream]) {
            $stream = Wrap-Tls -Stream $stream
            [void] $Transcript.Append("= TLS handshake completed`r`n")
        }
        $ended = $false
        foreach ($step in $Steps) {
            if ($step.Kind -eq 'read') {
                if (-not (Invoke-ReadStep -Stream $stream -Step $step)) { $ended = $true; break }
            } elseif ($step.Kind -eq 'send') {
                $stream.Write($step.Bytes, 0, $step.Bytes.Length)
                $stream.Flush()
                [void] $Transcript.Append("< $(ConvertTo-Hex -Bytes $step.Bytes)`r`n")
            } elseif ($step.Kind -eq 'pause') {
                Start-Sleep -Milliseconds $step.Milliseconds
                [void] $Transcript.Append("= paused $($step.Milliseconds) ms`r`n")
            } elseif ($step.Kind -eq 'tls') {
                if ($null -ne $reader.Pending -or $unconsumed.Count -gt 0) {
                    [void] $Transcript.Append("= tls refused: use read <N> before it, so no plain read is pending; session ended`r`n")
                    $ended = $true
                    break
                }
                try {
                    $stream = Wrap-Tls -Stream $stream -OfferHttp2:$step.OfferHttp2
                    [void] $Transcript.Append("= TLS handshake completed`r`n")
                } catch {
                    [void] $Transcript.Append("= TLS handshake failed: $($_.Exception.GetBaseException().Message)`r`n")
                    $ended = $true
                    break
                }
            } elseif ($step.Kind -eq 'shutdown') {
                $null = $stream.ShutdownAsync().GetAwaiter().GetResult()
                [void] $Transcript.Append("= server sent TLS close_notify and closed the connection`r`n")
                $ended = $true
                break
            } elseif ($step.Kind -eq 'reset') {
                # Close(0) on the socket sends RST alone; TcpClient.Close shuts down first, sending FIN.
                $client.Client.Close(0)
                $client.Close()
                [void] $Transcript.Append("= server reset the connection`r`n")
                $ended = $true
                break
            } else {
                [void] $Transcript.Append("= server closed the connection`r`n")
                $ended = $true
                break
            }
        }
        if (-not $ended) { [void] $Transcript.Append("= script ended; server closed the connection`r`n") }
    } catch [System.IO.IOException] {
        [void] $Transcript.Append("= curl closed the connection mid-send; session ended`r`n")
    } finally {
        foreach ($connection in $accepted) { $connection.Close() }
        # The session is over, so a reconnect is refused rather than left in the backlog,
        # where WinLDAP would wait minutes for an answer before curl could exit.
        $Listener.Stop()
    }
    return , @(, $received.ToArray())
}

function ConvertFrom-ExchangeScript {
    # The -Script file as a list of steps; see .PARAMETER Script.
    param([string] $Path)
    $steps = New-Object System.Collections.Generic.List[object]
    $lineNumber = 0
    foreach ($line in [System.IO.File]::ReadAllLines([System.IO.Path]::GetFullPath([System.IO.Path]::Combine((Get-Location).ProviderPath, $Path)))) {
        $lineNumber++
        $text = $line.Trim()
        if ($text.Length -eq 0 -or $text.StartsWith('#')) { continue }
        $verb = ($text -split '\s+', 2)[0]
        $argument = if ($text -match '^\S+\s+(.*)$') { $Matches[1] } else { '' }
        if ($verb -ceq 'send') {
            $steps.Add(@{ Kind = 'send'; Bytes = [byte[]] (ConvertFrom-EscapedResponse -Text $argument); Text = $text })
        } elseif ($verb -ceq 'pause' -and $argument -match '^\d+$') {
            $steps.Add(@{ Kind = 'pause'; Milliseconds = [int] $argument; Text = $text })
        } elseif ($verb -ceq 'tls' -and ($argument -eq '' -or $argument -ceq 'h2')) {
            $steps.Add(@{ Kind = 'tls'; OfferHttp2 = ($argument -ceq 'h2'); Text = $text })
        } elseif ($verb -ceq 'shutdown' -and $argument -eq '') {
            $steps.Add(@{ Kind = 'shutdown'; Text = $text })
        } elseif ($verb -ceq 'close' -and $argument -eq '') {
            $steps.Add(@{ Kind = 'close'; Text = $text })
        } elseif ($verb -ceq 'reset' -and $argument -eq '') {
            $steps.Add(@{ Kind = 'reset'; Text = $text })
        } elseif ($verb -ceq 'read' -and $argument -eq '') {
            $steps.Add(@{ Kind = 'read'; Framing = 'gap'; Text = $text })
        } elseif ($verb -ceq 'read' -and $argument -ceq 'ber') {
            $steps.Add(@{ Kind = 'read'; Framing = 'ber'; Text = $text })
        } elseif ($verb -ceq 'read' -and $argument -match '^\d+$' -and [int] $argument -gt 0) {
            $steps.Add(@{ Kind = 'read'; Framing = 'count'; ByteCount = [int] $argument; Text = $text })
        } else {
            throw "Script line ${lineNumber} is not a step: $text"
        }
    }
    return , $steps.ToArray()
}

function ConvertTo-DerElement {
    # One DER element: Tag, the definite length of Content, then Content.
    param([byte] $Tag, [byte[]] $Content)
    $length = $Content.Length
    $lengthBytes = if ($length -lt 0x80) { , [byte] $length }
        elseif ($length -lt 0x100) { [byte[]] (0x81, $length) }
        else { [byte[]] (0x82, ($length -shr 8), ($length -band 0xFF)) }
    return , ([byte[]] (@($Tag) + $lengthBytes + $Content))
}

function Write-ThrowawayCrl {
    # Writes a version 1 CRL issued and signed (SHA-256 with RSA) by Root, revoking
    # RevokedSerial when given and nothing otherwise, to Path as PEM. .NET Framework has no
    # CertificateRevocationListBuilder, so the DER is put together here.
    param([string] $Path, $Root, $RootKey, [byte[]] $RevokedSerial)
    $ascii = New-Object System.Text.ASCIIEncoding
    $now = [System.DateTime]::UtcNow
    $thisUpdate = ConvertTo-DerElement -Tag 0x17 -Content $ascii.GetBytes($now.AddMinutes(-5).ToString('yyMMddHHmmss') + 'Z')
    $nextUpdate = ConvertTo-DerElement -Tag 0x17 -Content $ascii.GetBytes($now.AddDays(1).ToString('yyMMddHHmmss') + 'Z')
    $sha256WithRsa = ConvertTo-DerElement -Tag 0x30 -Content ([byte[]] ((ConvertTo-DerElement -Tag 0x06 -Content ([byte[]] (0x2A, 0x86, 0x48, 0x86, 0xF7, 0x0D, 0x01, 0x01, 0x0B))) + [byte[]] (0x05, 0x00)))
    $tbsContent = [byte[]] ($sha256WithRsa + $Root.SubjectName.RawData + $thisUpdate + $nextUpdate)
    if ($null -ne $RevokedSerial) {
        $entry = ConvertTo-DerElement -Tag 0x30 -Content ([byte[]] ((ConvertTo-DerElement -Tag 0x02 -Content $RevokedSerial) + $thisUpdate))
        $tbsContent = [byte[]] ($tbsContent + (ConvertTo-DerElement -Tag 0x30 -Content $entry))
    }
    $tbs = ConvertTo-DerElement -Tag 0x30 -Content $tbsContent
    $signature = $RootKey.SignData($tbs, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $signatureBits = ConvertTo-DerElement -Tag 0x03 -Content ([byte[]] (@([byte] 0) + $signature))
    $crl = ConvertTo-DerElement -Tag 0x30 -Content ([byte[]] ($tbs + $sha256WithRsa + $signatureBits))
    $pem = "-----BEGIN X509 CRL-----`n" + [System.Convert]::ToBase64String($crl, [System.Base64FormattingOptions]::InsertLineBreaks).Replace("`r`n", "`n") + "`n-----END X509 CRL-----`n"
    [System.IO.File]::WriteAllText([System.IO.Path]::GetFullPath([System.IO.Path]::Combine((Get-Location).ProviderPath, $Path)), $pem, $ascii)
}

function New-ThrowawayRsaKey {
    # RSACng on Windows (Schannel needs it); RSACng does not exist elsewhere, where
    # RSA.Create gives an OpenSSL-backed key.
    if ([System.Environment]::OSVersion.Platform -eq [System.PlatformID]::Win32NT) {
        return New-Object System.Security.Cryptography.RSACng(2048)
    }
    return [System.Security.Cryptography.RSA]::Create(2048)
}

function New-IssuedByThrowawayRoot {
    # Signs Request with a throwaway root CA named by no store and writes the root's PEM
    # to RootCertificateFile. Neither certificate names a CRL or OCSP endpoint.
    param($Request, $Key, [string] $RootCertificateFile, [System.DateTimeOffset] $NotBefore, [System.DateTimeOffset] $NotAfter)
    $rootKey = New-ThrowawayRsaKey
    try {
        $rootRequest = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest('CN=Record-CurlExchange throwaway root', $rootKey, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $rootRequest.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension($true, $false, 0, $true)))
        $rootRequest.CertificateExtensions.Add((New-Object System.Security.Cryptography.X509Certificates.X509KeyUsageExtension(([System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign -bor [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::CrlSign), $true)))
        $root = $rootRequest.CreateSelfSigned($NotBefore.AddMinutes(-5), $NotAfter.AddDays(1))
        try {
            $pem = "-----BEGIN CERTIFICATE-----`n" + [System.Convert]::ToBase64String($root.RawData, [System.Base64FormattingOptions]::InsertLineBreaks) + "`n-----END CERTIFICATE-----`n"
            [System.IO.File]::WriteAllText($RootCertificateFile, $pem.Replace("`r`n", "`n"))
            $serial = New-Object byte[] 16
            [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($serial)
            $serial[0] = $serial[0] -band 0x7F
            $issued = $Request.Create($root, $NotBefore, $NotAfter, $serial)
            if ($TlsCorruptSignature) { $raw = $issued.RawData; $raw[$raw.Length - 1] = $raw[$raw.Length - 1] -bxor 1; $issued = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(,$raw) }
            if ($TlsEmptyCrlFile) { Write-ThrowawayCrl -Path $TlsEmptyCrlFile -Root $root -RootKey $rootKey -RevokedSerial $null }
            if ($TlsRevokingCrlFile) { Write-ThrowawayCrl -Path $TlsRevokingCrlFile -Root $root -RootKey $rootKey -RevokedSerial $serial }
            try {
                return [System.Security.Cryptography.X509Certificates.RSACertificateExtensions]::CopyWithPrivateKey($issued, $Key)
            } finally {
                $issued.Reset()
            }
        } finally {
            $root.Reset()
        }
    } finally {
        $rootKey.Dispose()
    }
}

function Get-SubjectPublicKeyInfo {
    # The DER SubjectPublicKeyInfo of Certificate's key: SEQUENCE { SEQUENCE { algorithm OID,
    # parameters }, BIT STRING key }. .NET Framework has no ExportSubjectPublicKeyInfo, so
    # it is put together from the parts PublicKey exposes.
    param($Certificate)
    function ConvertTo-Der {
        param([byte] $Tag, [byte[]] $Content)
        $length = $Content.Length
        $lengthBytes = if ($length -lt 0x80) { , [byte] $length }
            elseif ($length -lt 0x100) { [byte[]] (0x81, $length) }
            else { [byte[]] (0x82, ($length -shr 8), ($length -band 0xFF)) }
        return , ([byte[]] (@($Tag) + $lengthBytes + $Content))
    }
    $publicKey = $Certificate.PublicKey
    $oid = ConvertTo-Der -Tag 0x06 -Content ([System.Security.Cryptography.CryptoConfig]::EncodeOID($publicKey.Oid.Value) | Select-Object -Skip 2)
    $algorithm = ConvertTo-Der -Tag 0x30 -Content ([byte[]] ($oid + $publicKey.EncodedParameters.RawData))
    $key = ConvertTo-Der -Tag 0x03 -Content ([byte[]] (@([byte] 0) + $publicKey.EncodedKeyValue.RawData))
    return , (ConvertTo-Der -Tag 0x30 -Content ([byte[]] ($algorithm + $key)))
}

function New-ThrowawayTlsCertificate {
    # Schannel will not serve the ephemeral key CreateSelfSigned returns, so the
    # certificate is reloaded from its PFX export. Loaded without PersistKeySet, its key
    # container is deleted when the certificate is reset; no store is touched. With a
    # RootCertificateFile the leaf is issued by a throwaway root whose PEM is written there.
    param([string] $RootCertificateFile)
    $rsa = New-ThrowawayRsaKey
    try {
        $request = New-Object System.Security.Cryptography.X509Certificates.CertificateRequest('CN=127.0.0.1', $rsa, [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $alternativeNames = New-Object System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder
        $alternativeNames.AddIpAddress([System.Net.IPAddress]::Loopback)
        $request.CertificateExtensions.Add($alternativeNames.Build())
        $now = [System.DateTimeOffset]::UtcNow
        $selfSigned = if ([string]::IsNullOrEmpty($RootCertificateFile)) {
            $request.CreateSelfSigned($now.AddMinutes(-5), $now.AddDays(1))
        } else {
            New-IssuedByThrowawayRoot -Request $request -Key $rsa -RootCertificateFile $RootCertificateFile -NotBefore $now.AddMinutes(-5) -NotAfter $now.AddDays(1)
        }
        try {
            $pfx = $selfSigned.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx)
        } finally {
            $selfSigned.Reset()
        }
    } finally {
        $rsa.Dispose()
    }
    return New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(, $pfx)
}

if ([string]::IsNullOrEmpty($Curl)) { $Curl = Get-ReferenceCurlPath }
$responseBytes = New-Object System.Collections.Generic.List[byte[]]
foreach ($text in $Response) { $responseBytes.Add((ConvertFrom-EscapedResponse -Text $text)) }
function ConvertTo-ReplyOverrides {
    # 'VERB=reply' entries as a table of verb to the list of its replies, in order.
    param([string[]] $Entries, [string] $ParameterName)
    $overrides = @{}
    foreach ($entry in $Entries) {
        $separator = $entry.IndexOf('=')
        if ($separator -lt 1) { throw "$ParameterName '$entry' is not VERB=reply." }
        $overrideVerb = $entry.Substring(0, $separator).ToUpperInvariant()
        if (-not $overrides.ContainsKey($overrideVerb)) { $overrides[$overrideVerb] = New-Object System.Collections.Generic.List[string] }
        $overrides[$overrideVerb].Add([System.Text.Encoding]::GetEncoding(28591).GetString((ConvertFrom-EscapedResponse -Text $entry.Substring($separator + 1))))
    }
    return $overrides
}
$ftpOverrides = ConvertTo-ReplyOverrides -Entries $FtpReply -ParameterName 'FtpReply'
$smtpOverrides = ConvertTo-ReplyOverrides -Entries $SmtpReply -ParameterName 'SmtpReply'
$imapOverrides = ConvertTo-ReplyOverrides -Entries $ImapReply -ParameterName 'ImapReply'
$pop3Overrides = ConvertTo-ReplyOverrides -Entries $Pop3Reply -ParameterName 'Pop3Reply'
$tftpOverrides = ConvertTo-ReplyOverrides -Entries $TftpReply -ParameterName 'TftpReply'
foreach ($step in $tftpOverrides.Keys) {
    $reply = $tftpOverrides[$step][0]
    if ($reply -match '^PACKET ') {
        if ($step -notmatch '^(RRQ|WRQ|(ACK|DATA)\d{1,5})$' -or $reply -notmatch '^PACKET ([0-9a-fA-F]{2})+$') { throw "TftpReply '$step=$reply': 'PACKET <hex>' needs whole bytes in hex, on step RRQ, WRQ, ACK<n> or DATA<n>." }
    } elseif ($step -match '^(RRQ|WRQ)$') {
        if ($reply -notmatch '^ERROR (\d{1,5})( |$)' -or [int] $Matches[1] -gt 65535) { throw "TftpReply '$step=$reply': a request is answered 'ERROR <code> <text>', the code 0 to 65535." }
    } elseif ($step -match '^(ACK|DATA)\d{1,5}$') {
        if ($reply -ne 'DROP') { throw "TftpReply '$step=$reply': an ACK or DATA packet can only be DROP." }
    } else {
        throw "TftpReply '$step=$reply': the step is RRQ, WRQ, ACK<n> or DATA<n>."
    }
}
$scriptSteps = if ($Script) { ConvertFrom-ExchangeScript -Path $Script } else { $null }
$transcript = New-Object System.Text.StringBuilder
$uploadedData = New-Object System.IO.MemoryStream
$OutDirectory = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine((Get-Location).ProviderPath, $OutDirectory))
New-Item -ItemType Directory -Path $OutDirectory -Force | Out-Null

$tlsCertificate = if ($Tls -or $Script -or $Http3StalledOrigin -or $Ftp -or $Smtp -or $Imap -or $Pop3 -or $DohPort.Count -gt 0) { New-ThrowawayTlsCertificate -RootCertificateFile $TlsRootCertificateFile } else { $null }
if ($null -ne $tlsCertificate) {
    $publicKeyInfo = Get-SubjectPublicKeyInfo -Certificate $tlsCertificate
    $publicKeySha256 = [System.Convert]::ToBase64String([System.Security.Cryptography.SHA256]::Create().ComputeHash($publicKeyInfo))
    $CurlArgs = @($CurlArgs | ForEach-Object { $_.Replace('{TlsPublicKeySha256}', $publicKeySha256) })
    if ($TlsPublicKeyFile) {
        $TlsPublicKeyFile = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine((Get-Location).ProviderPath, $TlsPublicKeyFile))
        $pem = "-----BEGIN PUBLIC KEY-----`n" + [System.Convert]::ToBase64String($publicKeyInfo, [System.Base64FormattingOptions]::InsertLineBreaks).Replace("`r`n", "`n") + "`n-----END PUBLIC KEY-----`n"
        [System.IO.File]::WriteAllText($TlsPublicKeyFile, $pem, (New-Object System.Text.ASCIIEncoding))
        [System.IO.File]::WriteAllBytes($TlsPublicKeyFile + '.der', $publicKeyInfo)
    }
}
# -NoServer binds nothing: the caller's own server answers curl.
$listener = $null
$server = $null
if ($UnixSocket) {
    # AcceptTcpClient hands back a TcpClient over the accepted Unix socket, so the HTTP
    # server serves it unchanged. C#, not a PowerShell class, so no method needs this
    # runspace, which is busy waiting for curl.
    Add-Type -TypeDefinition @'
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;

public sealed class RecorderUnixEndPoint : EndPoint
{
    private readonly string _path;
    public RecorderUnixEndPoint(string path) { _path = path; }
    public override AddressFamily AddressFamily { get { return AddressFamily.Unix; } }
    public override SocketAddress Serialize()
    {
        byte[] path = Encoding.UTF8.GetBytes(_path);
        var address = new SocketAddress(AddressFamily.Unix, 2 + 108);
        for (int i = 0; i < path.Length; i++) { address[2 + i] = path[i]; }
        return address;
    }
    public override EndPoint Create(SocketAddress socketAddress) { return this; }
}

public sealed class RecorderUnixSocketListener
{
    private readonly Socket _socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    public RecorderUnixSocketListener(string path)
    {
        _socket.Bind(new RecorderUnixEndPoint(path));
        _socket.Listen(16);
    }
    public TcpClient AcceptTcpClient()
    {
        Socket accepted = _socket.Accept();
        var client = new TcpClient();
        client.Client.Dispose();
        client.Client = accepted;
        return client;
    }
    public void Stop() { _socket.Close(); }
}
'@
    $UnixSocket = [System.IO.Path]::GetFullPath([System.IO.Path]::Combine((Get-Location).ProviderPath, $UnixSocket))
    if (Test-Path -LiteralPath $UnixSocket) { Remove-Item -LiteralPath $UnixSocket -Force }
    $listener = New-Object RecorderUnixSocketListener($UnixSocket)
    $server = [System.Management.Automation.PowerShell]::Create()
} elseif (-not $NoServer -and -not $Tftp -and -not $Http3StalledOrigin) {
    $listener = New-Object System.Net.Sockets.TcpListener($ListenAddress, $Port)
    $listener.Start()
    $server = [System.Management.Automation.PowerShell]::Create()
}
$http2Proxy = $null
if ($Http2) {
    # C#, not PowerShell, so its thread needs no runspace. ALPN on the server side needs
    # SslServerAuthenticationOptions, which only PowerShell 7's .NET has. HPACK's Huffman
    # strings are decoded by .NET's own internal decoder, reached by reflection, so the
    # 257-code table is not copied here.
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

public sealed class RecorderHttp2Proxy
{
    private delegate int HuffmanDecoder(ReadOnlySpan<byte> source, ref byte[] destination);

    private static readonly string[] StaticNames =
    {
        ":authority", ":method", ":method", ":path", ":path", ":scheme", ":scheme", ":status", ":status", ":status",
        ":status", ":status", ":status", ":status", "accept-charset", "accept-encoding", "accept-language", "accept-ranges", "accept", "access-control-allow-origin",
        "age", "allow", "authorization", "cache-control", "content-disposition", "content-encoding", "content-language", "content-length", "content-location", "content-range",
        "content-type", "cookie", "date", "etag", "expect", "expires", "from", "host", "if-match", "if-modified-since",
        "if-none-match", "if-range", "if-unmodified-since", "last-modified", "link", "location", "max-forwards", "proxy-authenticate", "proxy-authorization", "range",
        "referer", "refresh", "retry-after", "server", "set-cookie", "strict-transport-security", "transfer-encoding", "user-agent", "vary", "via",
        "www-authenticate"
    };

    private static readonly string[] StaticValues =
    {
        "", "GET", "POST", "/", "/index.html", "http", "https", "200", "204", "206",
        "304", "400", "404", "500", "", "gzip, deflate"
    };

    private readonly TcpListener _listener;
    private readonly X509Certificate2 _certificate;
    private readonly string _alpn;
    private readonly int _status;
    private readonly byte[] _tunnelResponse;
    private readonly string _origin;
    private readonly StringBuilder _log = new StringBuilder();
    private readonly MemoryStream _received = new MemoryStream();
    private readonly List<KeyValuePair<string, string>> _dynamicTable = new List<KeyValuePair<string, string>>();
    private readonly HuffmanDecoder _huffman;
    private Thread _thread;

    private readonly int _resetCode;
    public bool OmitSettings { get; set; }
    public string Answer { get; set; } = "";
    private readonly string[] _headerFields;
    public string[] Frames { get; set; } = new string[0];
    public int AnswerAfterDataBytes { get; set; } = -1;

    public RecorderHttp2Proxy(TcpListener listener, X509Certificate2 certificate, string alpn, int status, byte[] tunnelResponse, string origin, int resetCode, string[] headerFields)
    {
        _resetCode = resetCode;
        _headerFields = headerFields ?? new string[0];
        _origin = origin;
        _listener = listener;
        _certificate = certificate;
        _alpn = alpn;
        _status = status;
        _tunnelResponse = tunnelResponse;
        MethodInfo decode = Type.GetType("System.Net.Http.HPack.Huffman, System.Net.Http", true)
            .GetMethod("Decode", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        _huffman = (HuffmanDecoder)Delegate.CreateDelegate(typeof(HuffmanDecoder), decode);
    }

    public string Log { get { lock (_log) { return _log.ToString(); } } }

    public byte[] Received { get { lock (_received) { return _received.ToArray(); } } }

    public void Start()
    {
        _thread = new Thread(Serve) { IsBackground = true };
        _thread.Start();
    }

    // curl has exited: give the connection a moment to finish, then stop waiting for one.
    public void Finish()
    {
        _thread.Join(2000);
        _listener.Stop();
        _thread.Join(6000);
    }

    private void Note(string line) { lock (_log) { _log.Append(line).Append('\n'); } }

    private static string Escape(byte[] bytes, int offset, int count)
    {
        return Encoding.Latin1.GetString(bytes, offset, count).Replace("\r", "\\r").Replace("\n", "\\n");
    }

    // One connection, or with a reset code every connection, each on a thread of its own since
    // curl holds the first open while it retries on the next, until Finish stops the listener.
    private void Serve()
    {
        var connections = new List<Thread>();
        for (int number = 1; ServeConnection(number, connections) && _resetCode >= 0; number++) { }
        foreach (Thread connection in connections) { connection.Join(6000); }
    }

    private bool ServeConnection(int number, List<Thread> connections)
    {
        TcpClient client;
        try { client = _listener.AcceptTcpClient(); }
        catch (SocketException) { if (number == 1) { Note("= curl opened no connection"); } return false; }
        catch (ObjectDisposedException) { if (number == 1) { Note("= curl opened no connection"); } return false; }
        if (_resetCode < 0) { ServeClient(client); return true; }
        Note("= connection " + number);
        var thread = new Thread(() => ServeClient(client)) { IsBackground = true };
        connections.Add(thread);
        thread.Start();
        return true;
    }

    private void ServeClient(TcpClient client)
    {
        using (client)
        {
            try
            {
                if (_origin.Length > 0 && _origin != "alpn") { ServePlainOrigin(client.GetStream()); return; }
                var tls = new SslStream(client.GetStream(), false);
                var options = new SslServerAuthenticationOptions
                {
                    ServerCertificate = _certificate,
                    EnabledSslProtocols = SslProtocols.Tls12,
                    ApplicationProtocols = _resetCode >= 0 ? new List<SslApplicationProtocol> { SslApplicationProtocol.Http2, SslApplicationProtocol.Http11 } : new List<SslApplicationProtocol> { _alpn == "h2" ? SslApplicationProtocol.Http2 : SslApplicationProtocol.Http11 }
                };
                tls.AuthenticateAsServer(options);
                tls.ReadTimeout = 5000;
                string negotiated = tls.NegotiatedApplicationProtocol.ToString();
                Note("= TLS handshake completed, ALPN " + (negotiated.Length == 0 ? "none" : negotiated));
                if (negotiated == "h2") { ServeHttp2(tls, new byte[0], false); } else if (_origin.Length > 0) { ServeHttp11Origin(tls, ReadHeaderBlock(tls)); } else { ServeHttp11(tls); }
            }
            catch (Exception exception)
            {
                Note("= " + exception.GetType().Name + ": " + exception.Message);
            }
        }
    }

    // Reads exactly count bytes, recording them; null when curl hung up or went quiet.
    private byte[] ReadExact(Stream stream, int count)
    {
        var buffer = new byte[count];
        int got = 0;
        while (got < count)
        {
            int read;
            try { read = stream.Read(buffer, got, count - got); }
            catch (IOException) { return null; }
            if (read <= 0) { return null; }
            got += read;
        }
        lock (_received) { _received.Write(buffer, 0, count); }
        return buffer;
    }

    private void WriteFrame(Stream stream, byte type, byte flags, int streamId, byte[] payload)
    {
        var frame = new byte[9 + payload.Length];
        frame[0] = (byte)(payload.Length >> 16);
        frame[1] = (byte)(payload.Length >> 8);
        frame[2] = (byte)payload.Length;
        frame[3] = type;
        frame[4] = flags;
        frame[5] = (byte)(streamId >> 24);
        frame[6] = (byte)(streamId >> 16);
        frame[7] = (byte)(streamId >> 8);
        frame[8] = (byte)streamId;
        Buffer.BlockCopy(payload, 0, frame, 9, payload.Length);
        stream.Write(frame, 0, frame.Length);
        stream.Flush();
    }

    private static byte[] BigEndian32(int value)
    {
        return new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };
    }

    // An origin on plain TCP: the first bytes tell prior knowledge (the HTTP/2 preface, which
    // starts "PRI ") from an HTTP/1.1 request. In h2c-upgrade mode a request asking for
    // "Upgrade: h2c" is answered 101; in every other mode it is answered as HTTP/1.1.
    private void ServePlainOrigin(Stream stream)
    {
        byte[] first = ReadExact(stream, 4);
        if (first == null) { Note("= curl hung up before sending anything"); return; }
        if (Encoding.Latin1.GetString(first) == "PRI ") { Note("= prior knowledge: curl opened with the HTTP/2 preface"); ServeHttp2(stream, first, false); return; }
        byte[] rest = ReadHeaderBlock(stream);
        if (rest == null) { Note("= curl hung up before its request ended"); return; }
        byte[] request = new byte[first.Length + rest.Length];
        Buffer.BlockCopy(first, 0, request, 0, first.Length);
        Buffer.BlockCopy(rest, 0, request, first.Length, rest.Length);
        string text = Encoding.Latin1.GetString(request);
        if (_origin == "h2c-upgrade" && text.ToLowerInvariant().Contains("\r\nupgrade: h2c\r\n"))
        {
            NoteLines("> ", text);
            byte[] switching = Encoding.Latin1.GetBytes("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: h2c\r\n\r\n");
            stream.Write(switching, 0, switching.Length);
            stream.Flush();
            NoteLines("< ", Encoding.Latin1.GetString(switching));
            ServeHttp2(stream, new byte[0], true);
            return;
        }
        ServeHttp11Origin(stream, request);
    }

    // An HTTP/1.1 answer to a request already read: the first Response, then wait for the hang-up.
    private void ServeHttp11Origin(Stream stream, byte[] request)
    {
        if (request == null) { Note("= curl hung up before its request ended"); return; }
        NoteLines("> ", Encoding.Latin1.GetString(request));
        stream.Write(_tunnelResponse, 0, _tunnelResponse.Length);
        stream.Flush();
        Note("< " + Escape(_tunnelResponse, 0, _tunnelResponse.Length));
        WaitForHangUp(stream);
    }

    // already: connection bytes the caller has read. upgraded: the request that asked for the
    // h2c upgrade becomes stream 1 and is answered once SETTINGS are out.
    private void ServeHttp2(Stream stream, byte[] already, bool upgraded)
    {
        byte[] more = ReadExact(stream, 24 - already.Length);
        if (more == null) { Note("= curl hung up before the connection preface"); return; }
        byte[] preface = new byte[24];
        Buffer.BlockCopy(already, 0, preface, 0, already.Length);
        Buffer.BlockCopy(more, 0, preface, already.Length, more.Length);
        Note("> PREFACE " + Escape(preface, 0, preface.Length));
        if (OmitSettings)
        {
            Note("= no SETTINGS sent");
        }
        else
        {
            WriteFrame(stream, 4, 0, 0, new byte[0]);
            Note("< SETTINGS");
        }
        var headerBlock = new MemoryStream();
        var tunnel = new MemoryStream();
        int tunnelStream = 0;
        if (upgraded) { tunnelStream = 1; AnswerConnect(stream, 1, false); }
        bool answered = false;
        // With AnswerAfterDataBytes, the answer and every WINDOW_UPDATE wait for that much DATA.
        bool answerPending = false;
        int heldWindow = 0;
        while (true)
        {
            byte[] head = ReadExact(stream, 9);
            if (head == null) { Note("= curl closed the connection"); return; }
            int length = (head[0] << 16) | (head[1] << 8) | head[2];
            byte type = head[3];
            byte flags = head[4];
            int streamId = ((head[5] & 0x7f) << 24) | (head[6] << 16) | (head[7] << 8) | head[8];
            byte[] payload = length == 0 ? new byte[0] : ReadExact(stream, length);
            if (payload == null) { Note("= curl closed the connection mid-frame"); return; }
            string frame = " stream " + streamId + " flags 0x" + flags.ToString("x2");
            switch (type)
            {
                case 0:
                {
                    int start = 0, end = length;
                    if ((flags & 0x8) != 0) { start = 1; end = length - payload[0]; }
                    Note("> DATA" + frame + " " + (end - start) + " bytes: " + Escape(payload, start, end - start));
                    tunnel.Write(payload, start, end - start);
                    if (answerPending)
                    {
                        heldWindow += length;
                        if (tunnel.Length >= AnswerAfterDataBytes)
                        {
                            answerPending = false;
                            AnswerConnect(stream, tunnelStream, false);
                            WriteFrame(stream, 8, 0, 0, BigEndian32(heldWindow));
                            WriteFrame(stream, 8, 0, tunnelStream, BigEndian32(heldWindow));
                            Note("< WINDOW_UPDATE streams 0 and " + tunnelStream + " increment " + heldWindow);
                        }
                    }
                    else if (end > start && !_sendSideClosed)
                    {
                        WriteFrame(stream, 8, 0, 0, BigEndian32(length));
                        WriteFrame(stream, 8, 0, streamId, BigEndian32(length));
                    }
                    if (!answered && streamId == tunnelStream && _status / 100 == 2 && tunnel.Length >= AnswerAfterDataBytes && Encoding.Latin1.GetString(tunnel.ToArray()).Contains("\r\n\r\n"))
                    {
                        answered = true;
                        if (_resetCode >= 0) { ResetStream(stream, streamId); break; }
                        WriteFrame(stream, 0, 1, streamId, _tunnelResponse);
                        Note("< DATA stream " + streamId + " flags 0x01 " + _tunnelResponse.Length + " bytes: " + Escape(_tunnelResponse, 0, _tunnelResponse.Length));
                    }
                    break;
                }
                case 1:
                case 9:
                {
                    int start = 0, end = length;
                    if (type == 1 && (flags & 0x8) != 0) { start = 1; end = length - payload[0]; }
                    if (type == 1 && (flags & 0x20) != 0) { start += 5; }
                    Note((type == 1 ? "> HEADERS" : "> CONTINUATION") + frame);
                    headerBlock.Write(payload, start, end - start);
                    if ((flags & 0x4) != 0)
                    {
                        bool connect = false;
                        foreach (KeyValuePair<string, string> field in DecodeHeaderBlock(headerBlock.ToArray()))
                        {
                            Note(">   " + field.Key + ": " + field.Value);
                            if (field.Key == ":method" && field.Value == "CONNECT") { connect = true; }
                        }
                        headerBlock.SetLength(0);
                        if (tunnelStream == 0)
                        {
                            tunnelStream = streamId;
                            if (AnswerAfterDataBytes >= 0 && !connect) { answerPending = true; }
                            else { AnswerConnect(stream, streamId, connect); }
                        }
                    }
                    break;
                }
                case 2: Note("> PRIORITY" + frame); break;
                case 3: Note("> RST_STREAM" + frame + " error " + ((payload[0] << 24) | (payload[1] << 16) | (payload[2] << 8) | payload[3])); break;
                case 4:
                    if ((flags & 0x1) != 0) { Note("> SETTINGS ACK"); break; }
                    var settings = new StringBuilder("> SETTINGS");
                    for (int i = 0; i + 6 <= length; i += 6)
                    {
                        settings.Append(' ').Append((payload[i] << 8) | payload[i + 1]).Append('=').Append((uint)((payload[i + 2] << 24) | (payload[i + 3] << 16) | (payload[i + 4] << 8) | payload[i + 5]));
                    }
                    Note(settings.ToString());
                    WriteFrame(stream, 4, 1, 0, new byte[0]);
                    Note("< SETTINGS ACK");
                    break;
                case 6:
                    Note("> PING" + frame);
                    if ((flags & 0x1) == 0) { WriteFrame(stream, 6, 1, 0, payload); Note("< PING ACK"); }
                    break;
                case 7:
                    Note("> GOAWAY last stream " + (((payload[0] & 0x7f) << 24) | (payload[1] << 16) | (payload[2] << 8) | payload[3]) + " error " + ((payload[4] << 24) | (payload[5] << 16) | (payload[6] << 8) | payload[7]) + (length > 8 ? " debug " + Escape(payload, 8, length - 8) : ""));
                    return;
                case 8: Note("> WINDOW_UPDATE" + frame + " increment " + ((payload[0] & 0x7f) << 24 | (payload[1] << 16) | (payload[2] << 8) | payload[3])); break;
                default: Note("> frame type " + type + frame + " " + length + " bytes"); break;
            }
        }
    }

    // :status as a literal without indexing (name index 8). A refusal, or the answer to a
    // request that is not a CONNECT (a forwarded GET), has no body and ends the stream.
    private void AnswerConnect(Stream stream, int streamId, bool connect)
    {
        if (_resetCode >= 0 && !(connect && AnswerAfterDataBytes >= 0)) { ResetStream(stream, streamId); return; }
        if (Answer.Length > 0 && !connect) { AnswerScenario(stream, streamId); return; }
        if (Frames.Length > 0) { SendFrames(stream, streamId); return; }
        var block = new List<byte> { 0x08 };
        AppendLiteral(block, _status.ToString());
        bool refused = _status / 100 != 2 || !connect;
        foreach (string headerField in _headerFields)
        {
            // A literal without indexing with a new name: 0x00, the name, then the value.
            int colon = headerField.IndexOf(':');
            block.Add(0x00);
            AppendLiteral(block, headerField.Substring(0, colon));
            AppendLiteral(block, headerField.Substring(colon + 1).Trim());
        }
        if (refused)
        {
            // content-length is static index 28: 15 in the 4-bit prefix, then 13.
            block.Add(0x0f);
            block.Add(0x0d);
            AppendLiteral(block, "0");
        }
        byte flags = (byte)(refused ? 0x05 : 0x04);
        WriteFrame(stream, 1, flags, streamId, block.ToArray());
        Note("< HEADERS stream " + streamId + " flags 0x" + flags.ToString("x2"));
        Note("<   :status: " + _status);
        foreach (string headerField in _headerFields) { Note("<   " + headerField); }
        if (refused) { Note("<   content-length: 0"); }
    }

    private void ResetStream(Stream stream, int streamId)
    {
        WriteFrame(stream, 3, 0, streamId, BigEndian32(_resetCode));
        Note("< RST_STREAM stream " + streamId + " error " + _resetCode);
    }

    // BL-3912: push, status:<value> and nostatus answers; each ends the stream with content-length 0.
    private void AnswerScenario(Stream stream, int streamId)
    {
        if (Answer == "push")
        {
            var promise = new List<byte> { 0, 0, 0, 2, 0x82, 0x86, 0x84 };
            WriteFrame(stream, 5, 0x04, streamId, promise.ToArray());
            Note("< PUSH_PROMISE stream " + streamId + " flags 0x04 promised stream 2");
        }
        var block = new List<byte>();
        string status = Answer.StartsWith("status:") ? Answer.Substring(7) : Answer == "push" ? "200" : null;
        if (status != null)
        {
            block.Add(0x08);
            AppendLiteral(block, status);
        }
        block.Add(0x0f);
        block.Add(0x0d);
        AppendLiteral(block, "0");
        WriteFrame(stream, 1, 0x05, streamId, block.ToArray());
        Note("< HEADERS stream " + streamId + " flags 0x05");
        Note(status != null ? "<   :status: " + status : "<   (no :status)");
        Note("<   content-length: 0");
    }

    // Set by a C entry: nothing more is sent, and DATA is still read, so curl sees a close rather than a reset.
    private bool _sendSideClosed;

    // The -Http2Frames answer: each HEADERS field a literal without indexing with a new name.
    private void SendFrames(Stream stream, int streamId)
    {
        foreach (string entry in Frames)
        {
            int blank = entry.IndexOf(' ');
            string kind = entry.Substring(0, blank);
            string content = entry.Substring(blank + 1);
            byte endStream = (byte)(kind.EndsWith("!") ? 0x01 : 0x00);
            if (kind == "B")
            {
                var raw = new byte[content.Length / 2];
                for (int index = 0; index < raw.Length; index++) { raw[index] = Convert.ToByte(content.Substring(index * 2, 2), 16); }
                stream.Write(raw, 0, raw.Length);
                stream.Flush();
                Note("< bytes " + content);
            }
            else if (kind == "C")
            {
                Note("< closed");
                var network = stream as System.Net.Sockets.NetworkStream;
                if (network != null) { network.Socket.Shutdown(System.Net.Sockets.SocketShutdown.Send); } else { stream.Close(); }
                _sendSideClosed = true;
                return;
            }
            else if (kind.StartsWith("H"))
            {
                var block = new List<byte>();
                foreach (string field in content.Split('|'))
                {
                    int colon = field.IndexOf(": ", 1, StringComparison.Ordinal);
                    block.Add(0x00);
                    AppendLiteral(block, field.Substring(0, colon));
                    AppendLiteral(block, field.Substring(colon + 2));
                    Note("<   " + field);
                }
                WriteFrame(stream, 1, (byte)(0x04 | endStream), streamId, block.ToArray());
                Note("< HEADERS stream " + streamId + " flags 0x" + (0x04 | endStream).ToString("x2"));
            }
            else
            {
                byte[] data = Encoding.Latin1.GetBytes(content.Replace("\\r", "\r").Replace("\\n", "\n"));
                WriteFrame(stream, 0, endStream, streamId, data);
                Note("< DATA stream " + streamId + " flags 0x" + endStream.ToString("x2") + " " + data.Length + " bytes: " + Escape(data, 0, data.Length));
            }
        }
    }

    private static void AppendLiteral(List<byte> block, string value)
    {
        block.Add((byte)value.Length);
        block.AddRange(Encoding.Latin1.GetBytes(value));
    }

    private static int ReadInteger(byte[] block, ref int position, int prefixBits)
    {
        int limit = (1 << prefixBits) - 1;
        int value = block[position++] & limit;
        if (value < limit) { return value; }
        int shift = 0;
        byte next;
        do
        {
            next = block[position++];
            value += (next & 0x7f) << shift;
            shift += 7;
        }
        while ((next & 0x80) != 0);
        return value;
    }

    private string ReadString(byte[] block, ref int position)
    {
        bool huffman = (block[position] & 0x80) != 0;
        int length = ReadInteger(block, ref position, 7);
        int start = position;
        position += length;
        if (!huffman) { return Encoding.Latin1.GetString(block, start, length); }
        byte[] decoded = new byte[length * 2 + 16];
        int count = _huffman(new ReadOnlySpan<byte>(block, start, length), ref decoded);
        return Encoding.Latin1.GetString(decoded, 0, count);
    }

    private KeyValuePair<string, string> Lookup(int index)
    {
        if (index <= StaticNames.Length)
        {
            return new KeyValuePair<string, string>(StaticNames[index - 1], index <= StaticValues.Length ? StaticValues[index - 1] : "");
        }
        return _dynamicTable[index - StaticNames.Length - 1];
    }

    // RFC 7541: indexed fields, literals with, without and never indexed, and size updates.
    // The dynamic table is never evicted: one CONNECT never fills it.
    private List<KeyValuePair<string, string>> DecodeHeaderBlock(byte[] block)
    {
        var fields = new List<KeyValuePair<string, string>>();
        int position = 0;
        while (position < block.Length)
        {
            byte first = block[position];
            if ((first & 0x80) != 0)
            {
                fields.Add(Lookup(ReadInteger(block, ref position, 7)));
            }
            else if ((first & 0xe0) == 0x20)
            {
                ReadInteger(block, ref position, 5);
            }
            else
            {
                bool indexed = (first & 0xc0) == 0x40;
                int index = ReadInteger(block, ref position, indexed ? 6 : 4);
                string name = index == 0 ? ReadString(block, ref position) : Lookup(index).Key;
                var field = new KeyValuePair<string, string>(name, ReadString(block, ref position));
                if (indexed) { _dynamicTable.Insert(0, field); }
                fields.Add(field);
            }
        }
        return fields;
    }

    // Reads up to and including the blank line ending a header block; null if curl stops first.
    private byte[] ReadHeaderBlock(Stream stream)
    {
        var block = new MemoryStream();
        while (true)
        {
            byte[] one = ReadExact(stream, 1);
            if (one == null) { return null; }
            block.WriteByte(one[0]);
            if (block.Length >= 4 && Encoding.Latin1.GetString(block.ToArray(), (int)block.Length - 4, 4) == "\r\n\r\n") { return block.ToArray(); }
        }
    }

    private void NoteLines(string prefix, string text)
    {
        foreach (string line in text.Split(new[] { "\r\n" }, StringSplitOptions.None)) { if (line.Length > 0) { Note(prefix + line); } }
    }

    // The http/1.1 fallback: a CONNECT answered with a status line, then the tunnelled request.
    private void ServeHttp11(Stream stream)
    {
        byte[] connect = ReadHeaderBlock(stream);
        if (connect == null) { Note("= curl hung up before its CONNECT ended"); return; }
        NoteLines("> ", Encoding.Latin1.GetString(connect));
        bool refused = _status / 100 != 2;
        string reason = _status == 200 ? "Connection established" : _status == 407 ? "Proxy Authentication Required" : "Status";
        string reply = "HTTP/1.1 " + _status + " " + reason + "\r\n" + (refused ? "Content-Length: 0\r\n" : "") + "\r\n";
        byte[] replyBytes = Encoding.Latin1.GetBytes(reply);
        stream.Write(replyBytes, 0, replyBytes.Length);
        stream.Flush();
        NoteLines("< ", reply);
        if (refused) { WaitForHangUp(stream); return; }
        byte[] request = ReadHeaderBlock(stream);
        if (request == null) { Note("= curl hung up before its tunnelled request ended"); return; }
        NoteLines(">   ", Encoding.Latin1.GetString(request));
        stream.Write(_tunnelResponse, 0, _tunnelResponse.Length);
        stream.Flush();
        Note("<   " + Escape(_tunnelResponse, 0, _tunnelResponse.Length));
        WaitForHangUp(stream);
    }

    private void WaitForHangUp(Stream stream)
    {
        while (ReadExact(stream, 1) != null) { }
        Note("= curl closed the connection");
    }
}
'@
    $server.Dispose()
    $server = $null
    $http2Proxy = New-Object RecorderHttp2Proxy($listener, $tlsCertificate, $ProxyAlpn, $ProxyStatus, $responseBytes[0], $(if ($Http2Origin) { $Http2Origin } else { '' }), $Http2ResetCode, [string[]] $Http2HeaderField)
    $http2Proxy.OmitSettings = [bool]$Http2NoSettings
    $http2Proxy.Answer = $Http2Answer
    $http2Proxy.Frames = [string[]] $Http2Frames
    $http2Proxy.AnswerAfterDataBytes = $RespondAfterBodyBytes
}
$dnsResponder = $null
if ($DnsPort.Count -gt 0 -or $DohPort.Count -gt 0) {
    # C#, not a PowerShell class, so its threads need no runspace; Windows PowerShell 5.1
    # compiles it as C# 5.
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public sealed class RecorderDnsResponder
{
    private readonly List<Socket> _sockets = new List<Socket>();
    private readonly List<TcpListener> _listeners = new List<TcpListener>();
    private readonly StringBuilder _log = new StringBuilder();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly IPAddress[] _answers;
    private readonly bool _truncate;
    private readonly byte[] _echConfigList;
    private readonly System.Security.Cryptography.X509Certificates.X509Certificate2 _dohCertificate;
    private int _responseCode;
    private readonly int _dohStatus;
    private readonly byte[] _dohBody;
    private readonly int _dohAaaaResponseCode;

    public RecorderDnsResponder(IPAddress address, int[] ports, int[] silentPorts, IPAddress[] answers, bool truncate, int responseCode, int[] dohPorts, byte[] echConfigList, System.Security.Cryptography.X509Certificates.X509Certificate2 dohCertificate, int dohStatus, byte[] dohBody, int dohAaaaResponseCode)
    {
        _responseCode = responseCode;
        _dohStatus = dohStatus;
        _dohBody = dohBody;
        _dohAaaaResponseCode = dohAaaaResponseCode;
        _answers = answers;
        _truncate = truncate;
        _echConfigList = echConfigList;
        _dohCertificate = dohCertificate;
        foreach (int port in dohPorts)
        {
            var doh = new TcpListener(address, port);
            doh.Start();
            _listeners.Add(doh);
            int dohPort = port;
            new Thread(delegate() { ServeDoh(doh, dohPort); }) { IsBackground = true }.Start();
        }
        foreach (int port in ports)
        {
            var udp = new Socket(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
            udp.Bind(new IPEndPoint(address, port));
            _sockets.Add(udp);
            bool silent = Array.IndexOf(silentPorts, port) >= 0;
            int boundPort = port;
            new Thread(delegate() { ServeUdp(udp, boundPort, silent); }) { IsBackground = true }.Start();
            var tcp = new TcpListener(address, port);
            tcp.Start();
            _listeners.Add(tcp);
            new Thread(delegate() { ServeTcp(tcp, boundPort); }) { IsBackground = true }.Start();
        }
    }

    public string Log { get { lock (_log) { return _log.ToString(); } } }

    public void Stop()
    {
        foreach (Socket socket in _sockets) { socket.Close(); }
        foreach (TcpListener listener in _listeners) { listener.Stop(); }
    }

    private void Record(string transport, int port, byte[] query, int length)
    {
        lock (_log)
        {
            _log.Append(_clock.ElapsedMilliseconds).Append(' ').Append(transport).Append(' ').Append(port).Append(' ');
            _log.Append(BitConverter.ToString(query, 0, length).Replace("-", string.Empty).ToLowerInvariant()).Append('\n');
        }
    }

    private void ServeUdp(Socket udp, int port, bool silent)
    {
        var buffer = new byte[65535];
        try
        {
            while (true)
            {
                EndPoint sender = new IPEndPoint(udp.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
                int length = udp.ReceiveFrom(buffer, ref sender);
                Record("udp", port, buffer, length);
                if (!silent)
                {
                    byte[] reply = Answer(buffer, length, _truncate);
                    udp.SendTo(reply, sender);
                }
            }
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    private void ServeTcp(TcpListener listener, int port)
    {
        try
        {
            while (true)
            {
                TcpClient client = listener.AcceptTcpClient();
                new Thread(delegate() { ServeTcpClient(client, port); }) { IsBackground = true }.Start();
            }
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
    }

    private void ServeTcpClient(TcpClient client, int port)
    {
        try
        {
            using (client)
            {
                NetworkStream stream = client.GetStream();
                while (true)
                {
                    byte[] prefix = ReadExactly(stream, 2);
                    if (prefix == null) { return; }
                    byte[] query = ReadExactly(stream, (prefix[0] << 8) | prefix[1]);
                    if (query == null) { return; }
                    Record("tcp", port, query, query.Length);
                    byte[] reply = Answer(query, query.Length, false);
                    stream.Write(new byte[] { (byte)(reply.Length >> 8), (byte)reply.Length }, 0, 2);
                    stream.Write(reply, 0, reply.Length);
                }
            }
        }
        catch (System.IO.IOException) { }
        catch (ObjectDisposedException) { }
    }

    private void ServeDoh(TcpListener listener, int port)
    {
        try
        {
            while (true)
            {
                TcpClient client = listener.AcceptTcpClient();
                new Thread(delegate() { ServeDohClient(client, port); }) { IsBackground = true }.Start();
            }
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
        catch (InvalidOperationException) { }
    }

    /// One DoH exchange per HTTPS/1.1 request: a POST's body or a GET's dns= parameter is the query.
    /// TLS, because a release curl only lets a DoH request use HTTPS.
    private void ServeDohClient(TcpClient client, int port)
    {
        try
        {
            using (client)
            {
                var stream = new System.Net.Security.SslStream(client.GetStream(), false);
                stream.AuthenticateAsServer(_dohCertificate, false, System.Security.Authentication.SslProtocols.Tls12, false);
                while (true)
                {
                    string head = ReadHead(stream);
                    if (head == null) { return; }
                    string[] lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    string[] requestLine = lines[0].Split(' ');
                    byte[] query;
                    if (requestLine[0] == "POST")
                    {
                        int length = 0;
                        foreach (string line in lines)
                        {
                            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) { length = int.Parse(line.Substring(15).Trim()); }
                        }
                        query = ReadExactly(stream, length);
                        if (query == null) { return; }
                    }
                    else
                    {
                        string target = requestLine[1];
                        int at = target.IndexOf("dns=", StringComparison.Ordinal);
                        string encoded = target.Substring(at + 4).Split('&')[0].Replace('-', '+').Replace('_', '/');
                        query = Convert.FromBase64String(encoded.PadRight(encoded.Length + (4 - encoded.Length % 4) % 4, '='));
                    }
                    Record("doh", port, query, query.Length);
                    byte[] reply = _dohBody ?? AnswerOverDoh(query);
                    byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 " + _dohStatus + " Answer\r\nContent-Type: application/dns-message\r\nContent-Length: " + reply.Length + "\r\n\r\n");
                    stream.Write(header, 0, header.Length);
                    stream.Write(reply, 0, reply.Length);
                }
            }
        }
        catch (System.IO.IOException) { }
        catch (System.Security.Authentication.AuthenticationException) { }
        catch (ObjectDisposedException) { }
    }

    private static string ReadHead(System.IO.Stream stream)
    {
        var head = new StringBuilder();
        while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            int b = stream.ReadByte();
            if (b < 0) { return null; }
            head.Append((char)b);
        }
        return head.ToString(0, head.Length - 4);
    }

    private static byte[] ReadExactly(System.IO.Stream stream, int count)
    {
        var bytes = new byte[count];
        int read = 0;
        while (read < count)
        {
            int n = stream.Read(bytes, read, count - read);
            if (n == 0) { return null; }
            read += n;
        }
        return bytes;
    }

    // The DNS answer, an AAAA query's with DohAaaaResponseCode when one is given.
    private byte[] AnswerOverDoh(byte[] query)
    {
        byte[] reply = Answer(query, query.Length, false);
        int end = 12;
        while (end < query.Length && query[end] != 0) { end += 1 + query[end]; }
        if (_dohAaaaResponseCode >= 0 && query[end + 2] == 28)
        {
            reply[3] = (byte)(0x80 | _dohAaaaResponseCode);
        }
        return reply;
    }

    /// The query's header and question, then one answer record per address of the asked family.
    private byte[] Answer(byte[] query, int length, bool truncate)
    {
        int end = 12;
        while (end < length && query[end] != 0) { end += 1 + query[end]; }
        end += 1 + 4;
        int type = (query[end - 4] << 8) | query[end - 3];
        var reply = new List<byte>();
        for (int i = 0; i < end; i++) { reply.Add(query[i]); }
        reply[2] = (byte)(truncate ? 0x83 : 0x81);
        reply[3] = (byte)(0x80 | _responseCode);
        for (int i = 6; i < 12; i++) { reply[i] = 0; }
        int answers = 0;
        if (!truncate && _responseCode == 0)
        {
            foreach (IPAddress address in _answers)
            {
                bool wanted = (type == 1 && address.AddressFamily == AddressFamily.InterNetwork)
                    || (type == 28 && address.AddressFamily == AddressFamily.InterNetworkV6);
                if (!wanted) { continue; }
                byte[] data = address.GetAddressBytes();
                reply.AddRange(new byte[] { 0xC0, 0x0C, (byte)(type >> 8), (byte)type, 0, 1, 0, 0, 0, 60, 0, (byte)data.Length });
                reply.AddRange(data);
                answers++;
            }
            if (type == 65 && _echConfigList != null)
            {
                // ServiceMode, priority 1, target ".", then ech=<list> (RFC 9460, key 5).
                int dataLength = 2 + 1 + 4 + _echConfigList.Length;
                reply.AddRange(new byte[] { 0xC0, 0x0C, 0, 65, 0, 1, 0, 0, 0, 60, (byte)(dataLength >> 8), (byte)dataLength });
                reply.AddRange(new byte[] { 0, 1, 0, 0, 5, (byte)(_echConfigList.Length >> 8), (byte)_echConfigList.Length });
                reply.AddRange(_echConfigList);
                answers++;
            }
        }
        reply[7] = (byte)answers;
        return reply.ToArray();
    }
}
'@
    $echConfigListBytes = if ($DnsEchConfigList) { [System.Convert]::FromBase64String($DnsEchConfigList) } else { $null }
    $dohBodyBytes = if ($DohBody) { [System.Text.Encoding]::UTF8.GetBytes($DohBody) } else { $null }
    $dnsResponder = New-Object RecorderDnsResponder($ListenAddress, $DnsPort, $DnsSilentPort, $DnsAnswerAddress, [bool] $DnsTruncate, $DnsResponseCode, $DohPort, $echConfigListBytes, $tlsCertificate, $DohStatus, $dohBodyBytes, $DohAaaaResponseCode)
}
$tftpResponder = $null
if ($Tftp) {
    # C#, not a PowerShell class, so its thread needs no runspace; Windows PowerShell 5.1
    # compiles it as C# 5.
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public sealed class RecorderTftpResponder
{
    private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);
    private readonly IPAddress _address;
    private readonly Socket _listen;
    private readonly byte[] _data;
    private readonly bool _noOack;
    private readonly int _idleMilliseconds;
    private readonly Dictionary<string, string> _overrides = new Dictionary<string, string>();
    private readonly HashSet<string> _dropped = new HashSet<string>();
    private readonly StringBuilder _log = new StringBuilder();
    private readonly MemoryStream _upload = new MemoryStream();
    private readonly Thread _thread;
    private Socket _transfer;
    private EndPoint _peer;
    private byte[] _firstAnswer;
    private byte[] _lastSent;

    public RecorderTftpResponder(IPAddress address, int port, byte[] data, bool noOack, int idleMilliseconds, string[] steps, string[] replies)
    {
        _address = address;
        _data = data;
        _noOack = noOack;
        _idleMilliseconds = idleMilliseconds;
        for (int i = 0; i < steps.Length; i++) { _overrides[steps[i]] = replies[i]; }
        _listen = new Socket(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        _listen.Bind(new IPEndPoint(address, port));
        _thread = new Thread(Serve) { IsBackground = true };
        _thread.Start();
    }

    public string Log { get { lock (_log) { return _log.ToString(); } } }

    public byte[] Uploaded { get { lock (_upload) { return _upload.ToArray(); } } }

    /// Ends the transfer, if it is still waiting, and gives the thread a moment to finish.
    public void Stop()
    {
        _listen.Close();
        Socket transfer = _transfer;
        if (transfer != null) { transfer.Close(); }
        _thread.Join(2000);
    }

    private void Serve()
    {
        try
        {
            var buffer = new byte[65536];
            EndPoint sender = new IPEndPoint(_address.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
            int length = _listen.ReceiveFrom(buffer, ref sender);
            byte[] request = Copy(buffer, length);
            Record('>', request);
            _peer = sender;
            _transfer = new Socket(_address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
            _transfer.Bind(new IPEndPoint(_address, 0));
            int opcode = Number(request, 0);
            if (opcode != 1 && opcode != 2)
            {
                Send(Error(4, "Illegal TFTP operation"), null);
                return;
            }
            string reply;
            SendInjected(opcode == 1 ? "RRQ" : "WRQ");
            if (_overrides.TryGetValue(opcode == 1 ? "RRQ" : "WRQ", out reply) && reply.StartsWith("ERROR "))
            {
                // "ERROR <code> <text>", checked by the script before the responder starts.
                string[] parts = reply.Split(new[] { ' ' }, 3);
                Send(Error(int.Parse(parts[1]), parts.Length > 2 ? parts[2] : string.Empty), null);
                return;
            }
            List<string> fields = Strings(request, 2);
            var options = new List<KeyValuePair<string, string>>();
            int blockSize = 512;
            for (int i = 2; i + 1 < fields.Count; i += 2)
            {
                string name = fields[i].ToLowerInvariant();
                if (name != "blksize" && name != "tsize" && name != "timeout") { continue; }
                string value = name == "tsize" && opcode == 1 ? _data.Length.ToString() : fields[i + 1];
                options.Add(new KeyValuePair<string, string>(fields[i], value));
                if (name == "blksize") { blockSize = int.Parse(value); }
            }
            bool oack = options.Count > 0 && !_noOack;
            if (!oack) { blockSize = 512; }
            if (opcode == 1) { ServeRead(oack, options, blockSize); } else { ServeWrite(oack, options, blockSize); }
        }
        catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    private void ServeRead(bool oack, List<KeyValuePair<string, string>> options, int blockSize)
    {
        int expectedAck = 0;
        bool finalSent = false;
        if (oack) { Send(Oack(options), null); } else { finalSent = SendDataBlock(expectedAck = 1, blockSize); }
        _firstAnswer = _lastSent;
        while (true)
        {
            bool fromListen;
            byte[] packet = Receive(out fromListen);
            if (packet == null) { return; }
            if (fromListen) { Resend(_firstAnswer); continue; }
            int opcode = Number(packet, 0);
            if (opcode == 5) { return; }
            if (opcode != 4 || packet.Length < 4) { continue; }
            int block = Number(packet, 2);
            if (block != expectedAck) { Resend(_lastSent); continue; }
            if (DropOnce("ACK" + block)) { continue; }
            SendInjected("ACK" + block);
            if (finalSent) { return; }
            expectedAck = (expectedAck + 1) & 0xFFFF;
            finalSent = SendDataBlock(expectedAck, blockSize);
        }
    }

    private void ServeWrite(bool oack, List<KeyValuePair<string, string>> options, int blockSize)
    {
        int expectedData = 1;
        if (oack) { Send(Oack(options), null); } else { Send(Ack(0), "ACK0"); }
        _firstAnswer = _lastSent;
        while (true)
        {
            bool fromListen;
            byte[] packet = Receive(out fromListen);
            if (packet == null) { return; }
            if (fromListen) { Resend(_firstAnswer); continue; }
            int opcode = Number(packet, 0);
            if (opcode == 5) { return; }
            if (opcode != 3 || packet.Length < 4) { continue; }
            int block = Number(packet, 2);
            // A repeated block means curl missed its ACK; acknowledge it again. After the
            // last block this keeps answering until curl stops asking.
            if (block != expectedData) { Resend(_lastSent); continue; }
            if (DropOnce("DATA" + block)) { continue; }
            lock (_upload) { _upload.Write(packet, 4, packet.Length - 4); }
            SendInjected("DATA" + block);
            Send(Ack(block), "ACK" + block);
            expectedData = (expectedData + 1) & 0xFFFF;
        }
    }

    /// Sends DATA block n of the file; true when it is the last one (shorter than a block).
    private bool SendDataBlock(int block, int blockSize)
    {
        long offset = (long)(block - 1) * blockSize;
        int length = (int)Math.Max(0, Math.Min(blockSize, _data.Length - offset));
        var packet = new byte[4 + length];
        packet[1] = 3;
        packet[2] = (byte)(block >> 8);
        packet[3] = (byte)block;
        if (length > 0) { Array.Copy(_data, offset, packet, 4, length); }
        Send(packet, "DATA" + block);
        return length < blockSize;
    }

    /// Sends the raw datagram a step is overridden with, "PACKET <hex>", once.
    private void SendInjected(string step)
    {
        string reply;
        if (!_overrides.TryGetValue(step, out reply) || !reply.StartsWith("PACKET ") || !_dropped.Add(step + " PACKET")) { return; }
        string hex = reply.Substring(7);
        var packet = new byte[hex.Length / 2];
        for (int i = 0; i < packet.Length; i++) { packet[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16); }
        _transfer.SendTo(packet, _peer);
        Record('<', packet);
    }

    /// True, once, when the step is overridden with DROP.
    private bool DropOnce(string step)
    {
        string reply;
        if (!_overrides.TryGetValue(step, out reply) || reply != "DROP" || _dropped.Contains(step)) { return false; }
        _dropped.Add(step);
        return true;
    }

    private void Send(byte[] packet, string step)
    {
        _lastSent = packet;
        if (step != null && DropOnce(step)) { return; }
        _transfer.SendTo(packet, _peer);
        Record('<', packet);
    }

    private void Resend(byte[] packet)
    {
        if (packet == null) { return; }
        _transfer.SendTo(packet, _peer);
        Record('<', packet);
    }

    /// The next datagram curl sends to either port, or null after the idle time.
    private byte[] Receive(out bool fromListen)
    {
        fromListen = false;
        var readable = new List<Socket> { _transfer, _listen };
        Socket.Select(readable, null, null, _idleMilliseconds * 1000);
        if (readable.Count == 0) { return null; }
        Socket socket = readable[0];
        fromListen = socket == _listen;
        var buffer = new byte[65536];
        EndPoint sender = new IPEndPoint(_address.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
        int length = socket.ReceiveFrom(buffer, ref sender);
        byte[] packet = Copy(buffer, length);
        Record('>', packet);
        return packet;
    }

    private static byte[] Ack(int block)
    {
        return new byte[] { 0, 4, (byte)(block >> 8), (byte)block };
    }

    private static byte[] Error(int code, string text)
    {
        var packet = new List<byte> { 0, 5, (byte)(code >> 8), (byte)code };
        packet.AddRange(Latin1.GetBytes(text));
        packet.Add(0);
        return packet.ToArray();
    }

    private static byte[] Oack(List<KeyValuePair<string, string>> options)
    {
        var packet = new List<byte> { 0, 6 };
        foreach (KeyValuePair<string, string> option in options)
        {
            packet.AddRange(Latin1.GetBytes(option.Key));
            packet.Add(0);
            packet.AddRange(Latin1.GetBytes(option.Value));
            packet.Add(0);
        }
        return packet.ToArray();
    }

    private static int Number(byte[] packet, int offset)
    {
        return packet.Length < offset + 2 ? -1 : (packet[offset] << 8) | packet[offset + 1];
    }

    /// The NUL-terminated strings from the offset on; a last one without its NUL is kept.
    private static List<string> Strings(byte[] packet, int offset)
    {
        var strings = new List<string>();
        int start = offset;
        for (int i = offset; i < packet.Length; i++)
        {
            if (packet[i] != 0) { continue; }
            strings.Add(Latin1.GetString(packet, start, i - start));
            start = i + 1;
        }
        if (start < packet.Length) { strings.Add(Latin1.GetString(packet, start, packet.Length - start)); }
        return strings;
    }

    private static byte[] Copy(byte[] buffer, int length)
    {
        var bytes = new byte[length];
        Array.Copy(buffer, bytes, length);
        return bytes;
    }

    private static string Describe(byte[] packet)
    {
        int opcode = Number(packet, 0);
        switch (opcode)
        {
            case 1:
            case 2:
            {
                List<string> fields = Strings(packet, 2);
                var text = new StringBuilder(opcode == 1 ? "RRQ" : "WRQ");
                if (fields.Count > 0) { text.Append(' ').Append(fields[0]); }
                if (fields.Count > 1) { text.Append(' ').Append(fields[1]); }
                for (int i = 2; i + 1 < fields.Count; i += 2) { text.Append(' ').Append(fields[i]).Append('=').Append(fields[i + 1]); }
                return text.ToString();
            }
            case 3:
                return "DATA " + Number(packet, 2) + " " + Math.Max(0, packet.Length - 4) + " bytes";
            case 4:
                return "ACK " + Number(packet, 2);
            case 5:
            {
                List<string> fields = Strings(packet, 4);
                return "ERROR " + Number(packet, 2) + (fields.Count > 0 ? " " + fields[0] : string.Empty);
            }
            case 6:
            {
                List<string> fields = Strings(packet, 2);
                var text = new StringBuilder("OACK");
                for (int i = 0; i + 1 < fields.Count; i += 2) { text.Append(' ').Append(fields[i]).Append('=').Append(fields[i + 1]); }
                return text.ToString();
            }
            default:
                return "opcode " + opcode;
        }
    }

    private void Record(char direction, byte[] packet)
    {
        lock (_log)
        {
            _log.Append(direction).Append(' ');
            _log.Append(BitConverter.ToString(packet).Replace("-", string.Empty).ToLowerInvariant());
            _log.Append(' ').Append(Describe(packet)).Append('\n');
        }
    }
}
'@
    $tftpSteps = [string[]] @($tftpOverrides.Keys)
    $tftpReplies = [string[]] @($tftpSteps | ForEach-Object { $tftpOverrides[$_][0] })
    $tftpResponder = New-Object RecorderTftpResponder($ListenAddress, $Port, [byte[]] (ConvertFrom-EscapedResponse -Text $TftpData), [bool] $TftpNoOack, $TftpIdleMilliseconds, $tftpSteps, $tftpReplies)
}
$http3Origin = $null
if ($Http3StalledOrigin) {
    # System.Net.Quic (msquic) is the server; the HTTP/3 frames are the few bytes written here.
    # The QPACK field section is two zero prefix bytes, then static index 25 (':status: 200')
    # or, for another status, a literal value with that entry's name.
    Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Quic;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

public sealed class RecorderHttp3StalledOrigin
{
    private readonly StringBuilder _log = new StringBuilder();
    private readonly MemoryStream _received = new MemoryStream();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly CancellationTokenSource _stop = new CancellationTokenSource();
    private readonly List<object> _kept = new List<object>();
    private readonly IPEndPoint _endPoint;
    private readonly X509Certificate2 _certificate;
    private readonly byte[] _body;
    private readonly string _status;
    private readonly bool _endsStream;
    private QuicListener _listener;
    public byte[] RawAnswer { get; set; }
    private readonly long _resetCode;
    private readonly bool _resetsBeforeAnswer;
    private int _connections;
    private int _requests;

    public RecorderHttp3StalledOrigin(IPAddress address, int port, X509Certificate2 certificate, string status, byte[] body, bool endsStream, long resetCode, bool resetsBeforeAnswer)
    {
        if (body.Length > 16383) { throw new ArgumentException("The HTTP/3 body must be at most 16383 bytes."); }
        _endPoint = new IPEndPoint(address, port);
        _certificate = certificate;
        _status = status;
        _body = body;
        _endsStream = endsStream;
        _resetCode = resetCode;
        _resetsBeforeAnswer = resetsBeforeAnswer;
    }

    public string Log { get { lock (_log) { return _log.ToString(); } } }

    public byte[] Received { get { lock (_received) { return _received.ToArray(); } } }

    public void Start()
    {
        var protocols = new List<SslApplicationProtocol> { SslApplicationProtocol.Http3 };
        _listener = QuicListener.ListenAsync(new QuicListenerOptions
        {
            ListenEndPoint = _endPoint,
            ApplicationProtocols = protocols,
            ConnectionOptionsCallback = (connection, hello, token) => new ValueTask<QuicServerConnectionOptions>(new QuicServerConnectionOptions
            {
                DefaultStreamErrorCode = 0x10c,
                DefaultCloseErrorCode = 0x100,
                IdleTimeout = TimeSpan.FromMinutes(5),
                MaxInboundBidirectionalStreams = 100,
                MaxInboundUnidirectionalStreams = 10,
                ServerAuthenticationOptions = new SslServerAuthenticationOptions { ServerCertificate = _certificate, ApplicationProtocols = protocols },
            }),
        }).AsTask().GetAwaiter().GetResult();
        Task.Run(AcceptConnectionsAsync);
    }

    public void Finish()
    {
        // Give the client's last frames a moment to arrive before the endpoint goes.
        Thread.Sleep(1000);
        _stop.Cancel();
        _listener.DisposeAsync().AsTask().Wait(2000);
    }

    private async Task AcceptConnectionsAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                QuicConnection connection = await _listener.AcceptConnectionAsync(_stop.Token);
                int number = ++_connections;
                Record("connection " + number + " accepted");
                Task serve = Task.Run(() => ServeConnectionAsync(connection, number));
            }
            catch (Exception error)
            {
                if (!_stop.IsCancellationRequested) { Record("accept failed: " + error.Message); }
                return;
            }
        }
    }

    private async Task ServeConnectionAsync(QuicConnection connection, int number)
    {
        try
        {
            QuicStream control = await connection.OpenOutboundStreamAsync(QuicStreamType.Unidirectional, _stop.Token);
            lock (_kept) { _kept.Add(connection); _kept.Add(control); }
            // Stream type 0 (control), then an empty SETTINGS frame.
            await control.WriteAsync(new byte[] { 0x00, 0x04, 0x00 }, _stop.Token);
            while (true)
            {
                QuicStream stream = await connection.AcceptInboundStreamAsync(_stop.Token);
                lock (_kept) { _kept.Add(stream); }
                string name = "connection " + number + " stream " + stream.Id;
                Record(name + " opened (" + stream.Type + ")");
                Task read = Task.Run(() => ReadStreamAsync(stream, name));
                if (stream.Type == QuicStreamType.Bidirectional)
                {
                    Task watch = Task.Run(() => WatchWritesAsync(stream, name));
                }
            }
        }
        catch (QuicException error)
        {
            Record("connection " + number + " ended: " + Describe(error));
        }
        catch (OperationCanceledException) { }
    }

    private async Task ReadStreamAsync(QuicStream stream, string name)
    {
        var buffer = new byte[16384];
        bool isAnswered = false;
        try
        {
            while (true)
            {
                int count = await stream.ReadAsync(buffer, _stop.Token);
                if (count == 0) { Record(name + " received FIN"); return; }
                Record(name + " received " + BitConverter.ToString(buffer, 0, Math.Min(count, 64)).Replace("-", string.Empty).ToLowerInvariant() + " (" + count + " bytes)");
                if (stream.Type != QuicStreamType.Bidirectional) { continue; }
                lock (_received) { _received.Write(buffer, 0, count); }
                if (isAnswered) { continue; }
                isAnswered = true;
                bool isReset = Interlocked.Increment(ref _requests) == 1 && _resetCode >= 0;
                if (!isReset || !_resetsBeforeAnswer)
                {
                    bool endsStream = _endsStream && !isReset;
                    await AnswerAsync(stream, endsStream);
                    Record(name + " sent HEADERS :status " + _status + " and DATA of " + _body.Length + " bytes, stream " + (endsStream ? "ended" : "left open"));
                }
                if (isReset) { Task reset = Task.Run(() => ResetAsync(stream, name)); }
            }
        }
        catch (QuicException error) { Record(name + " read ended: " + Describe(error)); }
        catch (OperationCanceledException) { }
    }

    private async Task ResetAsync(QuicStream stream, string name)
    {
        // RESET_STREAM drops what is not yet delivered, so an answer is given time to arrive.
        try { await Task.Delay(_resetsBeforeAnswer ? 0 : 500, _stop.Token); }
        catch (OperationCanceledException) { return; }
        Record(name + " reset with 0x" + _resetCode.ToString("x"));
        stream.Abort(QuicAbortDirection.Write, _resetCode);
    }

    private async Task AnswerAsync(QuicStream stream, bool endsStream)
    {
        if (RawAnswer != null)
        {
            await stream.WriteAsync(RawAnswer, endsStream, _stop.Token);
            return;
        }

        var answer = new MemoryStream();
        if (_status == "200")
        {
            answer.Write(new byte[] { 0x01, 0x03, 0x00, 0x00, 0xd9 }, 0, 5);
        }
        else
        {
            // HEADERS of 8 bytes: the prefix, a literal naming static index 25, a 3-byte value.
            answer.Write(new byte[] { 0x01, 0x08, 0x00, 0x00, 0x5f, 0x0a, 0x03 }, 0, 7);
            answer.Write(Encoding.ASCII.GetBytes(_status), 0, 3);
        }

        if (_body.Length > 0)
        {
            // DATA, its length as a two-byte variable-length integer.
            answer.Write(new byte[] { 0x00, (byte)(0x40 | (_body.Length >> 8)), (byte)_body.Length }, 0, 3);
            answer.Write(_body, 0, _body.Length);
        }
        await stream.WriteAsync(answer.ToArray(), endsStream, _stop.Token);
    }

    private async Task WatchWritesAsync(QuicStream stream, string name)
    {
        try { await stream.WritesClosed; }
        catch (QuicException error) { Record(name + " writes closed by the client: " + Describe(error)); }
        catch (OperationCanceledException) { }
    }

    private static string Describe(QuicException error)
    {
        return error.QuicError + (error.ApplicationErrorCode.HasValue ? " 0x" + error.ApplicationErrorCode.Value.ToString("x") : string.Empty);
    }

    private void Record(string line)
    {
        lock (_log) { _log.Append(_clock.ElapsedMilliseconds).Append(" ms ").Append(line).Append('\n'); }
    }
}
'@
    $body = [System.Text.Encoding]::GetEncoding(28591).GetString($responseBytes[0])
    $status = if ($body -match '^HTTP/\S+ (\d{3})') { $Matches[1] } else { '200' }
    $bodyStart = $body.IndexOf("`r`n`r`n")
    $body = if ($bodyStart -ge 0) { $body.Substring($bodyStart + 4) } else { '' }
    $http3Origin = New-Object RecorderHttp3StalledOrigin($ListenAddress, $Port, $tlsCertificate, $status, [System.Text.Encoding]::GetEncoding(28591).GetBytes($body), [bool] $Http3EndStream, $Http3ResetCode, [bool] $Http3ResetBeforeAnswer)
    if ($Http3Frames.Count -gt 0) {
        # A QUIC variable-length integer, and a QPACK prefix integer of $prefixBits bits under $pattern.
        function ConvertTo-QuicVarint([int] $value) { if ($value -lt 64) { [byte] $value } else { [byte] (0x40 -bor ($value -shr 8)); [byte] ($value -band 0xff) } }
        function ConvertTo-QpackInteger([int] $value, [int] $prefixBits, [int] $pattern) {
            $limit = (1 -shl $prefixBits) - 1
            if ($value -lt $limit) { return [byte] ($pattern -bor $value) }
            [byte] ($pattern -bor $limit)
            for ($rest = $value - $limit; $rest -ge 128; $rest = $rest -shr 7) { [byte] (($rest -band 0x7f) -bor 0x80) }
            [byte] $rest
        }
        $latin1 = [System.Text.Encoding]::GetEncoding(28591)
        $answer = New-Object System.Collections.Generic.List[byte]
        foreach ($frame in $Http3Frames) {
            if ($frame -eq '-') { continue }
            $content = $frame.Substring(2).Replace('\r', "`r").Replace('\n', "`n")
            $payload = New-Object System.Collections.Generic.List[byte]
            if ($frame[0] -eq 'D') {
                $type = 0
                $payload.AddRange([byte[]] $latin1.GetBytes($content))
            } else {
                $type = 1
                # The two zero prefix bytes, then literal field lines with literal names.
                $payload.Add(0); $payload.Add(0)
                foreach ($field in $content.Split('|')) {
                    $colon = $field.IndexOf(':', 1)
                    $name = [byte[]] $latin1.GetBytes($field.Substring(0, $colon))
                    $value = [byte[]] $latin1.GetBytes(($field.Substring($colon + 1) -replace '^ ', ''))
                    $payload.AddRange([byte[]] @(ConvertTo-QpackInteger $name.Length 3 0x20)); $payload.AddRange($name)
                    $payload.AddRange([byte[]] @(ConvertTo-QpackInteger $value.Length 7 0)); $payload.AddRange($value)
                }
            }
            $answer.Add([byte] $type)
            $answer.AddRange([byte[]] @(ConvertTo-QuicVarint $payload.Count))
            $answer.AddRange([byte[]] $payload.ToArray())
        }
        $http3Origin.RawAnswer = $answer.ToArray()
    }
}
# The sink never answers; the datagrams wait in its receive buffer until curl exits.
$udpSinkClient = $null
if ($UdpSink) {
    $udpSinkClient = New-Object System.Net.Sockets.UdpClient(New-Object System.Net.IPEndPoint($ListenAddress, $Port))
    $udpSinkClient.Client.ReceiveBufferSize = 8MB
}
try {
    if ($NoServer -or $Tftp) {
        $serverRun = $null
    } elseif ($Http3StalledOrigin) {
        $serverRun = $null
        $http3Origin.Start()
    } elseif ($Http2) {
        $serverRun = $null
        $http2Proxy.Start()
    } elseif ($Ftp) {
        [void] $server.AddScript($serveFtpSession).AddArgument($listener).AddArgument($ftpOverrides).AddArgument([byte[]] (ConvertFrom-EscapedResponse -Text $FtpData)).AddArgument($transcript).AddArgument($uploadedData).AddArgument($tlsCertificate).AddArgument([bool] $Tls).AddArgument($FtpIdleMilliseconds).AddArgument($ListenAddress).AddArgument($sessionHelpers.ToString()).AddArgument($FtpDataHoldMilliseconds).AddArgument([bool] $FtpCccAwaitsCloseNotify).AddArgument([bool] $FtpDataReset).AddArgument([bool] $FtpDialBeforeOpening).AddArgument([bool] $FtpDataKeepOpen).AddArgument([string[]] @($FtpProxyReply))
    } elseif ($Smtp) {
        [void] $server.AddScript($serveSmtpSession).AddArgument($listener).AddArgument($smtpOverrides).AddArgument($transcript).AddArgument($tlsCertificate).AddArgument([bool] $Tls).AddArgument($SmtpIdleMilliseconds).AddArgument($sessionHelpers.ToString())
    } elseif ($Imap) {
        [void] $server.AddScript($serveImapSession).AddArgument($listener).AddArgument($imapOverrides).AddArgument([byte[]] (ConvertFrom-EscapedResponse -Text $ImapMessage)).AddArgument($transcript).AddArgument($tlsCertificate).AddArgument([bool] $Tls).AddArgument($ImapIdleMilliseconds).AddArgument($sessionHelpers.ToString())
    } elseif ($Pop3) {
        [void] $server.AddScript($servePop3Session).AddArgument($listener).AddArgument($pop3Overrides).AddArgument([byte[]] (ConvertFrom-EscapedResponse -Text $Pop3Message)).AddArgument($transcript).AddArgument($tlsCertificate).AddArgument([bool] $Tls).AddArgument($Pop3IdleMilliseconds).AddArgument($sessionHelpers.ToString())
    } elseif ($Script) {
        [void] $server.AddScript($serveScriptedSession).AddArgument($listener).AddArgument($scriptSteps).AddArgument($transcript).AddArgument($tlsCertificate).AddArgument([bool] $Tls).AddArgument($ScriptIdleMilliseconds).AddArgument($ScriptGapMilliseconds).AddArgument($sessionHelpers.ToString())
    } elseif ($ServeConcurrently) {
        [void] $server.AddScript($serveConcurrentConnections).AddArgument($listener).AddArgument($responseBytes).AddArgument($ConcurrentAnswerDelayMilliseconds).AddArgument($transcript)
    } else {
        # One connection per Response entry unless -Connections says otherwise, so a --retry attempt after a 503 is answered with the next entry (BL-3825).
        $serveConnectionCount = if ($PSBoundParameters.ContainsKey('Connections') -or $AnswerHeldRequests -gt 0) { $Connections } else { [Math]::Max(1, $Response.Count) }
        [void] $server.AddScript($serveConnections).AddArgument($listener).AddArgument($responseBytes).AddArgument($serveConnectionCount).AddArgument($ResponseDelayMilliseconds).AddArgument([bool] $Reset).AddArgument($RespondAfterBodyBytes).AddArgument($tlsCertificate).AddArgument($HoldOpenMilliseconds).AddArgument([bool] $TlsCloseNotify).AddArgument($AnswerHeldRequests).AddArgument([bool] $ResetAfterResponse).AddArgument([bool] $HalfCloseAfterResponse).AddArgument($RequestReadMilliseconds).AddArgument($RefuseAfterConnection).AddArgument($RefuseMilliseconds).AddArgument($readSizes).AddArgument([bool] $TlsRequestClientCertificate).AddArgument([bool] $ResetWithoutDraining)
    }
    if ($null -ne $server) { $serverRun = $server.BeginInvoke() }

    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $Curl
    $startInfo.Arguments = (@($CurlArgs | ForEach-Object { ConvertTo-CommandLineArgument -Argument $_ }) -join ' ')
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.CreateNoWindow = $true

    # The standard input writer takes the console's input encoding, whose UTF-8 byte order
    # mark would reach curl ahead of StandardInput; Latin-1 has none. Windows PowerShell 5.1
    # has no ProcessStartInfo.StandardInputEncoding to set instead.
    $consoleInputEncoding = [System.Console]::InputEncoding
    [System.Console]::InputEncoding = [System.Text.Encoding]::GetEncoding(28591)
    try {
        $curlClock = [System.Diagnostics.Stopwatch]::StartNew()
        $curlProcess = [System.Diagnostics.Process]::Start($startInfo)
    } finally {
        [System.Console]::InputEncoding = $consoleInputEncoding
    }
    try {
        $standardInputBytes = ConvertFrom-EscapedResponse -Text $StandardInput
        $curlProcess.StandardInput.BaseStream.Write($standardInputBytes, 0, $standardInputBytes.Length)
        $curlProcess.StandardInput.Close()
        $stdout = New-Object System.IO.MemoryStream
        $stderr = New-Object System.IO.MemoryStream
        # Both pipes drain at once, so curl never blocks on a full one.
        $stdoutCopy = $curlProcess.StandardOutput.BaseStream.CopyToAsync($stdout)
        $stderrCopy = $curlProcess.StandardError.BaseStream.CopyToAsync($stderr)
        # PeakWorkingSet64 cannot be read once the process has exited on every platform,
        # so sample it every 10 ms while waiting and keep the largest reading.
        $peakWorkingSetBytes = [long] 0
        $peakSamples = 0
        while (-not $curlProcess.WaitForExit(10)) {
            try {
                $curlProcess.Refresh()
                $peakWorkingSetBytes = [System.Math]::Max($peakWorkingSetBytes, $curlProcess.PeakWorkingSet64)
                $peakSamples++
            } catch [System.InvalidOperationException] {
                # The process finished between the wait and the read.
            }
        }
        $curlClock.Stop()
        # WaitForExit(int) can return before the redirected pipes reach end of stream.
        $curlProcess.WaitForExit()
        [System.Threading.Tasks.Task]::WaitAll(@($stdoutCopy, $stderrCopy))
        $exitCode = $curlProcess.ExitCode
    } finally {
        $curlProcess.Dispose()
    }

    $requests = @()
    if ($null -ne $server) {
        # A connection curl did not open would block the server forever; stopping the
        # listener ends the wait. Give an accepted connection a moment to finish first.
        [void] $serverRun.AsyncWaitHandle.WaitOne(2000)
        $listener.Stop()
        $requests = $server.EndInvoke($serverRun)
        if ($server.Streams.Error.Count -gt 0) { throw $server.Streams.Error[0] }
    }
    if ($null -ne $http2Proxy) {
        $http2Proxy.Finish()
        $requests = @(, @(, $http2Proxy.Received))
        [void] $transcript.Append($http2Proxy.Log)
    }

    if ($null -ne $tftpResponder) { $tftpResponder.Stop() }
    if ($null -ne $http3Origin) {
        $http3Origin.Finish()
        $requests = @(, @(, $http3Origin.Received))
        [void] $transcript.Append($http3Origin.Log)
    }

    $udpDatagrams = New-Object System.Text.StringBuilder
    if ($null -ne $udpSinkClient) {
        $sender = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
        while ($udpSinkClient.Available -gt 0) {
            $datagram = $udpSinkClient.Receive([ref] $sender)
            [void] $udpDatagrams.Append(([System.BitConverter]::ToString($datagram) -replace '-', '').ToLowerInvariant()).Append("`n")
        }
    }
} finally {
    if ($null -ne $udpSinkClient) { $udpSinkClient.Close() }
    if ($null -ne $dnsResponder) { $dnsResponder.Stop() }
    if ($null -ne $tftpResponder) { $tftpResponder.Stop() }
    if ($null -ne $listener) { $listener.Stop() }
    if ($UnixSocket -and (Test-Path -LiteralPath $UnixSocket)) { Remove-Item -LiteralPath $UnixSocket -Force }
    if ($null -ne $server) { $server.Dispose() }
    # Reset deletes the key container the PFX import created.
    if ($null -ne $tlsCertificate) { $tlsCertificate.Reset() }
}

$requestBytes = New-Object System.IO.MemoryStream
foreach ($request in $requests) {
    foreach ($bytes in $request) { $requestBytes.Write($bytes, 0, $bytes.Length) }
}

if (-not $NoServer -and -not $Tftp) { [System.IO.File]::WriteAllBytes((Join-Path $OutDirectory 'request.bin'), $requestBytes.ToArray()) }
if ($readSizes.Count -gt 0) { [System.IO.File]::WriteAllLines((Join-Path $OutDirectory 'reads.txt'), $readSizes) }
[System.IO.File]::WriteAllBytes((Join-Path $OutDirectory 'stdout.bin'), $stdout.ToArray())
[System.IO.File]::WriteAllBytes((Join-Path $OutDirectory 'stderr.txt'), $stderr.ToArray())
[System.IO.File]::WriteAllText((Join-Path $OutDirectory 'exitcode.txt'), [string] $exitCode, [System.Text.Encoding]::ASCII)
if ($Ftp) {
    [System.IO.File]::WriteAllText((Join-Path $OutDirectory 'transcript.txt'), $transcript.ToString(), [System.Text.Encoding]::GetEncoding(28591))
    [System.IO.File]::WriteAllBytes((Join-Path $OutDirectory 'upload.bin'), $uploadedData.ToArray())
}
if ($UdpSink) {
    [System.IO.File]::WriteAllText((Join-Path $OutDirectory 'datagrams.txt'), $udpDatagrams.ToString(), [System.Text.Encoding]::ASCII)
}
if ($Tftp) {
    [System.IO.File]::WriteAllText((Join-Path $OutDirectory 'datagrams.txt'), $tftpResponder.Log, [System.Text.Encoding]::GetEncoding(28591))
    [System.IO.File]::WriteAllBytes((Join-Path $OutDirectory 'upload.bin'), $tftpResponder.Uploaded)
}
if ($null -ne $dnsResponder) {
    [System.IO.File]::WriteAllText((Join-Path $OutDirectory 'dns.txt'), $dnsResponder.Log, [System.Text.Encoding]::ASCII)
}
if ($Smtp -or $Imap -or $Pop3 -or $Script -or $Http2 -or $Http3StalledOrigin -or $ServeConcurrently) {
    [System.IO.File]::WriteAllText((Join-Path $OutDirectory 'transcript.txt'), $transcript.ToString(), [System.Text.Encoding]::GetEncoding(28591))
}
$curlExecutable = $Curl
if (Test-Path -LiteralPath $Curl -PathType Leaf) {
    $curlExecutable = (Resolve-Path -LiteralPath $Curl).ProviderPath
} else {
    $curlCommand = Get-Command $Curl -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $curlCommand) { $curlExecutable = $curlCommand.Source }
}
$timing = [ordered] @{
    executable = $curlExecutable
    elapsedMilliseconds = [long] $curlClock.ElapsedMilliseconds
    peakWorkingSetBytes = [long] $peakWorkingSetBytes
    samples = [int] $peakSamples
}
[System.IO.File]::WriteAllText((Join-Path $OutDirectory 'timing.json'), (ConvertTo-Json -InputObject $timing -Compress), (New-Object System.Text.UTF8Encoding($false)))

Write-Host "curl exited $exitCode after $($curlClock.ElapsedMilliseconds) ms; fixtures written to $OutDirectory"
