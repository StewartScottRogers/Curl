# Curl.Extended.Protocol.Smb.UnitLibrary

Phase 5.

SMB/CIFS file access (an extension since curl 8.23.0 dropped SMB, ADR-1528), speaking curl 8.21.0's SMBv1 (`NT LM 0.12`) on every platform
(ADR-0200).

**URL schemes:** `smb`, `smbs`

`SmbProtocolHandler` downloads a file, or uploads one with `-T`. `SmbUrlPath` splits the
share from the URL's path; `SmbSessionEstablisher` (BL-595) sends `SmbNegotiateRequest`,
reads `SmbNegotiateResponse`'s challenge and answers it with `SmbSessionSetupRequest`,
whose NTLMv1 LM and NT responses come from `Curl.Ntlm`'s
`NtlmResponseComputation.ComputeV1`; then `SmbFileTransfer` sends `SmbTreeConnectRequest`,
`SmbOpenRequest` (reading `SmbOpenResponse`), then for a download (BL-596)
`SmbReadRequest` until a short `SmbReadResponse`, or for an upload (BL-597)
`SmbWriteRequest` until `SmbWriteResponse`'s counts reach the source's size, then
`SmbCloseRequest` and `SmbTreeDisconnectRequest`, each framed by `SmbMessageHeader`.
`SmbMessageReader` frames every reply as curl's `smb_recv_message` does. A share or file name
outside ASCII goes to a server offering `CAP_UNICODE` as UTF-16LE (`SmbUnicodeName`, ADR-1745), as do
the session setup's strings for such a user or domain (ADR-1768); every other string is sent as bytes. An upload source
that cannot seek (`-T -`) is refused with exit 55, as curl refuses an upload of unknown
size.
A file that shrinks during a transfer fails it: exit 18 downloading, exit 26 uploading (ADR-1825).
An upload with `-a` or `-C` must never truncate or overwrite the remote file: it is opened with
`FILE_OPEN_IF` and written at its end only (ADR-1694).
An open refused with a sharing violation ends with exit 9, saying the file is in use (ADR-1790).

This library may reference `Curl.Protocol.Abstractions.UnitLibrary` and, of the
hand-built libraries ADR-0120 lists, `Curl.Ntlm.UnitLibrary`; nothing else horizontal.
Referencing another protocol library is a build break, and
`Curl.Protocol.Abstractions.UnitTests` fails if one appears.

Never construct a `Socket`, `SslStream` or `HttpClient` here. Take `IConnection`
so the tests in the matching `.UnitTests` project can drive this code from a
recorded byte stream with no network. `Curl.Extended.Protocol.Smb.UnitTests`'
`SmbRecordedExchange` holds the bytes measured from Linux curl on 2026-09-29, for the
session, the download and the upload.
