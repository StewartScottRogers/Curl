# CurlSurface: curl's transfer surface for the memcached and memcacheds schemes

curl's generic transfer options and URL errors checked for `memcached://` and `memcacheds://` (run with `-k`) through the real command line, in process
(`MemcachedTransferSurfaceCases` in `Conformance/Extended/Curl.Conformance.Extended.UnitTests/CurlSurface/Transfer/Memcached/`).
Each transfer sends `get k` to a stand-in that answers with the value `v` or with `SERVER_ERROR busy`. Expected values
come from curl 8.22.0's manual page (curl.se/docs/manpage.html) and ADR-1999.

| ID | Level | Requirement | Covered by |
|----|-------|-------------|------------|
| CurlSurface:verbose-memcached-1 | MUST | `-v` writes curl's connection line to standard error and only the value to standard output; exit 0. | MemcachedTransferSurfaceCases.Verbose_SuccessfulGet_WritesTheConnectionLineToStandardError |
| CurlSurface:output-memcached-1 | MUST | `-o file` writes the value to the file and nothing to standard output; exit 0. | MemcachedTransferSurfaceCases.Output_File_WritesTheValueToTheFileAndNothingToStandardOutput |
| CurlSurface:remote-name-memcached-1 | MUST | `-O` writes the value to a file named `k`, the URL's last path segment; exit 0. | MemcachedTransferSurfaceCases.RemoteName_WritesTheValueToAFileNamedForTheUrlsLastSegment |
| CurlSurface:write-out-memcached-1 | MUST | `-w` writes every variable after the value, `%{size_download}` the value's length. | MemcachedTransferSurfaceCases.WriteOut_SuccessfulGet_WritesEveryVariableAfterTheValue |
| CurlSurface:fail-memcached-1 | MUST | `--fail` on a server error stays exit 8, not 22; nothing on standard output. | MemcachedTransferSurfaceCases.Fail_ErrorReply_StaysExit8 |
| CurlSurface:fail-with-body-memcached-1 | MUST | `--fail-with-body` on a server error stays exit 8; nothing on standard output. | MemcachedTransferSurfaceCases.FailWithBody_ErrorReply_StaysExit8 |
| CurlSurface:max-time-memcached-1 | MUST | `-m 5` against a server that never answers exits 28 at the deadline on the injected clock. | MemcachedTransferSurfaceCases.MaxTime_ServerNeverAnswers_Exits28AtTheDeadline |
| CurlSurface:url-bad-port-memcached-1 | MUST | A port past 65535 is exit 3 with curl's reason. | MemcachedTransferSurfaceCases.BadPort_EndsWithExit3 |
| CurlSurface:url-bad-percent-encoding-memcached-1 | MUST | A bad percent-encoding in the host is exit 3 with curl's reason. | MemcachedTransferSurfaceCases.BadPercentEncoding_EndsWithExit3 |
| CurlSurface:url-space-memcached-1 | MUST | A space in the host is exit 3 with curl's reason. | MemcachedTransferSurfaceCases.SpaceInTheHost_EndsWithExit3 |
| CurlSurface:unresolvable-host-memcached-1 | MUST | A host that does not resolve is exit 6. | MemcachedTransferSurfaceCases.UnresolvableHost_EndsWithExit6 |
| CurlSurface:connection-refused-memcached-1 | MUST | A refused connection is exit 7. | MemcachedTransferSurfaceCases.ConnectionRefused_EndsWithExit7 |
| CurlSurface:silent-memcached-1 | MUST | `-s` on a malformed URL writes nothing; exit 3. | MemcachedTransferSurfaceCases.Silent_MalformedUrl_WritesNothing |
| CurlSurface:show-error-memcached-1 | MUST | `-s -S` on a malformed URL writes only the error message; exit 3. | MemcachedTransferSurfaceCases.ShowError_MalformedUrl_WritesOnlyTheErrorMessage |
| CurlSurface:silent-refused-memcached-1 | MUST | `-s` on a refused connection writes nothing; exit 7. | MemcachedTransferSurfaceCases.Silent_ConnectionRefused_WritesNothing |
| CurlSurface:verbose-memcacheds-1 | MUST | `-v` writes curl's connection line to standard error and only the value to standard output; exit 0. | MemcachedTransferSurfaceCases.Verbose_SuccessfulGet_WritesTheConnectionLineToStandardError |
| CurlSurface:output-memcacheds-1 | MUST | `-o file` writes the value to the file and nothing to standard output; exit 0. | MemcachedTransferSurfaceCases.Output_File_WritesTheValueToTheFileAndNothingToStandardOutput |
| CurlSurface:remote-name-memcacheds-1 | MUST | `-O` writes the value to a file named `k`, the URL's last path segment; exit 0. | MemcachedTransferSurfaceCases.RemoteName_WritesTheValueToAFileNamedForTheUrlsLastSegment |
| CurlSurface:write-out-memcacheds-1 | MUST | `-w` writes every variable after the value, `%{size_download}` the value's length. | MemcachedTransferSurfaceCases.WriteOut_SuccessfulGet_WritesEveryVariableAfterTheValue |
| CurlSurface:fail-memcacheds-1 | MUST | `--fail` on a server error stays exit 8, not 22; nothing on standard output. | MemcachedTransferSurfaceCases.Fail_ErrorReply_StaysExit8 |
| CurlSurface:fail-with-body-memcacheds-1 | MUST | `--fail-with-body` on a server error stays exit 8; nothing on standard output. | MemcachedTransferSurfaceCases.FailWithBody_ErrorReply_StaysExit8 |
| CurlSurface:max-time-memcacheds-1 | MUST | `-m 5` against a server that never answers exits 28 at the deadline on the injected clock. | MemcachedTransferSurfaceCases.MaxTime_ServerNeverAnswers_Exits28AtTheDeadline |
| CurlSurface:url-bad-port-memcacheds-1 | MUST | A port past 65535 is exit 3 with curl's reason. | MemcachedTransferSurfaceCases.BadPort_EndsWithExit3 |
| CurlSurface:url-bad-percent-encoding-memcacheds-1 | MUST | A bad percent-encoding in the host is exit 3 with curl's reason. | MemcachedTransferSurfaceCases.BadPercentEncoding_EndsWithExit3 |
| CurlSurface:url-space-memcacheds-1 | MUST | A space in the host is exit 3 with curl's reason. | MemcachedTransferSurfaceCases.SpaceInTheHost_EndsWithExit3 |
| CurlSurface:unresolvable-host-memcacheds-1 | MUST | A host that does not resolve is exit 6. | MemcachedTransferSurfaceCases.UnresolvableHost_EndsWithExit6 |
| CurlSurface:connection-refused-memcacheds-1 | MUST | A refused connection is exit 7. | MemcachedTransferSurfaceCases.ConnectionRefused_EndsWithExit7 |
| CurlSurface:silent-memcacheds-1 | MUST | `-s` on a malformed URL writes nothing; exit 3. | MemcachedTransferSurfaceCases.Silent_MalformedUrl_WritesNothing |
| CurlSurface:show-error-memcacheds-1 | MUST | `-s -S` on a malformed URL writes only the error message; exit 3. | MemcachedTransferSurfaceCases.ShowError_MalformedUrl_WritesOnlyTheErrorMessage |
| CurlSurface:silent-refused-memcacheds-1 | MUST | `-s` on a refused connection writes nothing; exit 7. | MemcachedTransferSurfaceCases.Silent_ConnectionRefused_WritesNothing |
