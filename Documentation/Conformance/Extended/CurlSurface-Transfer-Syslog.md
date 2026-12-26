# CurlSurface: curl's transfer options for the syslog scheme

`syslog` (UDP port 514, the default `--syslog-transport`) sends `-d x` to a collector that answers nothing, as every
syslog collector does. curl has no `syslog` scheme, so each answer is the extension's (ADR-1972). The cases are in
`Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/Syslog/SyslogTransferSurfaceCases.cs`.

| ID | Level | Requirement | Covered by |
|----|-------|-------------|------------|
| CurlSurface:Verbose-Syslog-1 | MUST | `syslog`: `-v` writes `* Established connection to localhost (127.0.0.1 port 514) from ...` to standard error and nothing to standard output; exit 0. | SyslogTransferSurfaceCases.Verbose_Datagram_WritesTheConnectionLineToStandardError |
| CurlSurface:Output-Syslog-1 | MUST | `syslog`: `-o file` writes no byte, to the file or to standard output, because syslog has no reply; exit 0. | SyslogTransferSurfaceCases.OutputOption_WritesNoReplyBecauseSyslogHasNone |
| CurlSurface:RemoteName-Syslog-1 | MUST | `syslog`: `--remote-name` writes no byte, because syslog has no reply; exit 0. | SyslogTransferSurfaceCases.OutputOption_WritesNoReplyBecauseSyslogHasNone |
| CurlSurface:WriteOut-Syslog-1 | MUST | `syslog`: `-w` after a send writes `%{exitcode}` 0, the URL, `%{scheme}` `syslog`, `%{remote_ip}` 127.0.0.1, `%{remote_port}` 514 and `%{size_download}` 0. | SyslogTransferSurfaceCases.WriteOut_SentMessage_WritesEveryVariable |
| CurlSurface:Fail-Syslog-1 | MUST | `syslog`: `--fail` changes nothing: no reply can report an error; exit 0. | SyslogTransferSurfaceCases.OptionThatNeedsAReply_ChangesNothing |
| CurlSurface:FailWithBody-Syslog-1 | MUST | `syslog`: `--fail-with-body` changes nothing: no reply can report an error; exit 0. | SyslogTransferSurfaceCases.OptionThatNeedsAReply_ChangesNothing |
| CurlSurface:MaxTime-Syslog-1 | MUST | `syslog`: `-m 2` changes nothing in a send that waits for no reply; exit 0. | SyslogTransferSurfaceCases.OptionThatNeedsAReply_ChangesNothing |
| CurlSurface:connection-refused-syslog-1 | MUST | `syslog`: `--syslog-transport tcp` to port 1 ends with exit 7 (manual, "EXIT CODES" 7). Over UDP nothing is reported. | SyslogTransferSurfaceCases.TcpToAPortNothingAnswers_EndsWithExit7 |
| CurlSurface:unresolvable-host-syslog-1 | MUST | `syslog`: host `nohost.invalid` ends with exit 6 and `curl: (6) Could not resolve host: nohost.invalid`. | SyslogTransferSurfaceCases.UnresolvableHost_EndsWithExit6 |
| CurlSurface:url-bad-port-syslog-1 | MUST | `syslog`: a port past 65535 ends with exit 3 and curl's reason on standard error. | SyslogTransferSurfaceCases.MalformedUrl_EndsWithExit3AndCurlsReason |
| CurlSurface:url-bad-percent-encoding-syslog-1 | MUST | `syslog`: a `%` not followed by two hex digits in the host ends with exit 3 and `Bad hostname`. | SyslogTransferSurfaceCases.MalformedUrl_EndsWithExit3AndCurlsReason |
| CurlSurface:url-space-syslog-1 | MUST | `syslog`: a space in the host ends with exit 3 and `Bad hostname`. | SyslogTransferSurfaceCases.MalformedUrl_EndsWithExit3AndCurlsReason |
| CurlSurface:silent-syslog-1 | MUST | `syslog`: `-s` on a malformed URL ends with exit 3 and writes nothing (manual, "-s"). | SyslogTransferSurfaceCases.Silent_MalformedUrl_WritesNothing |
| CurlSurface:show-error-syslog-1 | MUST | `syslog`: `-s -S` on a malformed URL ends with exit 3 and writes only the error message (manual, "-S"). | SyslogTransferSurfaceCases.MalformedUrl_EndsWithExit3AndCurlsReason |
