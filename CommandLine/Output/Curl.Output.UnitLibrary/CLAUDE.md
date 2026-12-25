# Curl.Output.UnitLibrary

Phase 1.

The 76 --write-out variables, progress meter, verbose and trace formatting.

`TransferWriteOutVariables` reads every libcurl-measured `-w` variable from a `Curl.Api` `TransferInfo`, as curl's `tool_writeout.c` reads them with `curl_easy_getinfo`; the tool's own (`%{exitcode}`, `%{url}`, `%{filename_effective}`, the headers, `%{certs}` and the like) stay with the result and report. `WriteOutTransferInfo.FromReport` is the one place a report becomes those info fields; `Curl.Engine`'s `TransferInfoFromReport` starts from it (ADR-0553, BL-2319). This library references `Curl.Api.UnitLibrary` for `TransferInfo`, never a protocol library.

`ParallelProgressMeterText` writes the text of a `-Z` run's combined progress meter as curl 8.21.0's
`progress_meter` in `src/tool_progress.c` does: the header line, and status lines with five-column
sizes (`max5data`) and eight-column times (`time2str`). The figures come from `Curl.Console`
(ADR-0155, BL-521).

`PeerCertificateText` prints one certificate for `%{certs}` as curl 8.21.0 does: it is a
port of `Curl_extract_certinfo` in curl's `lib/vtls/x509asn1.c`, with `DerReader`,
`X509CertificateFields` and `DerText` porting the lenient ASN.1 parser under it (ADR-0054).
Keep it a port: change it only against that source or a measurement of real curl. That is
the Schannel build's layout; `PeerCertificateText.FormatFor` prints the OpenSSL build's
instead for `TlsBackend.OpenSsl` (`OpenSslPeerCertificateText`, a port of `ossl_certchain`
in `lib/vtls/openssl.c` and the OpenSSL printers it calls), and `TransferWriteOutVariables`
picks the platform's (ADR-0926, CGR-091).

`-w %time{format}` has one dialect per C runtime (`WriteOutTimeDialect`):
`WindowsCRuntimeTimeFormat` (ADR-0038) and `GlibcTimeFormat`, a port of curl's `outtime`
rewrite and glibc's `strftime` in the C locale (ADR-0078). The glibc one is checked
against every row of `CommandLine/Output/Curl.Output.UnitTests/Fixtures/glibc-time-format.json`, measured
from real curl 8.21.0; change it only against a new measurement, added to that fixture.

A TLS handshake is worded for `-v` and the trace dumps as the `TlsBackend` the writer is
given (ADR-0085): Schannel's two ALPN lines, or the OpenSSL build's lines from
`OpenSslHandshakeText`, `OpenSslCertificateText`, `OpenSslDistinguishedNameText` (a port
of OpenSSL's `X509_NAME_print_ex` with curl's flags) and `OpenSslSecurityBits` (a port of
`ossl_ifc_ffc_compute_security_bits`). The OpenSSL build's other TLS lines for `-v` and
the trace dumps (where each TLS message is also dumped as `=> Send SSL data` or
`<= Recv SSL data`) come
from `OpenSslMessageText` (`ossl_trace`: `TLSv1.3 (OUT), TLS handshake, Client hello (1):`),
`OpenSslTrustText` (the `SSL Trust` lines) and `OpenSslHostNameText` (`ossl_verifyhost` and
`hostcheck.c`: the `subjectAltName` lines; the common name is never read, curl 8.24.0). Keep them ports: change them only against OpenSSL's
or curl's source, or a measurement of the OpenSSL build of curl.

Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`
so the tests in the matching `.UnitTests` project can drive this code from a
recorded byte stream with no network.

`DiagnosticLogWriter` is Curl's own `--log-level` log (ADR-0222), not curl's `-v`: it writes
`[<UTC timestamp>] [<level>] [<component>] <message>` and the caller's line end, one whole
flushed line per call under a lock, escapes CR and LF in a message as `\r` and `\n`, and
stops writing after the first `IOException` from its target. It is never built at
`none`; components get `NoDiagnosticLog.Instance` instead. The format is a contract users
may grep: change it only by a new ADR.

`StyledHeaderLines` and `StyledHeaderStream` style `-i`/`-I` header lines on a terminal under
`--styled-output` as curl 8.21.0's `tool_header_cb` does: the name in bold (`ESC[1m`, then
`ESC[22m` on Windows or `ESC[0m` elsewhere) and, off Windows, a `Location` value as an OSC 8
hyperlink to the URL it resolves to (ADR-0246, BL-736). When to style is `Curl.Console`'s
decision. Change the bytes only against curl's `src/tool_cb_hdr.c` or a measurement.
