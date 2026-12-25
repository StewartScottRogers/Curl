# Curl.Extension.ResumableUpload.UnitLibrary

The resumable upload extension (ADR-0999), for `--resumable-upload`. Namespace
`Curl.Extension.ResumableUpload`. It references the base class library, `Curl.Protocol.Abstractions`
(for `ITransferContext`) and `Curl.Extension.Abstractions` (for `ITransferHook`), never `Curl.Original.Protocol.Http` or
another extension.

- `ResumableUploadExtension` holds the `--resumable-upload` flag, the description `curl --extended-help`
  lists and `HookFor`, which gives the transfer hook only when the flag was given (ADR-1151).
  `Curl.Extension.Composition` registers all three in its option, description and transfer hook catalogues.

- `Transfer/ResumableUploadTransferHook` uploads an http or https transfer's `-T` body in place of curl's
  handler (ADR-1103): `OPTIONS` picks `TusUploadProtocol`, or `IetfUploadProtocol` only when they state an `Upload-Limit`, and otherwise, or when the `OPTIONS` connection breaks, the plain `-T` upload of curl's handler (`next`), so a server without support never gets the body-less creation (ADR-1658); `ResumableUploadFlow`
  creates the upload with a request that has no body, only `Content-Length: 0`, so that `--digest` and `--ntlm` never
  send it again after a 2xx (ADR-1428), appends, and after a broken connection or a `409` retrieves the offset and appends from it. No append is larger than the `max-append-size` of the last `Upload-Limit` stated (ADR-1742). A 2xx append stating a smaller `Upload-Offset` is followed by an append from it while it advances (ADR-1742). An append is not resent when its reused connection dies, and one refused for good, or left short, ends with exit 22 (ADR-1685, ADR-1742), as does a refused creation, with or without `-f` (ADR-1743), which reports `%{size_upload}` 0. The
  empty probe curl's handler may send before an append for `--digest` or `--ntlm` carries the protocol's
  `AppendProbeHeaders` (`HttpRequestOptions.AuthProbeHeaders`), for the IETF draft `Upload-Complete: ?0` (ADR-1440).
  `ResumableUploadSession` sends each request through the rest of curl's transfer (`next`, with a
  `ResumableUploadRequestContext`), so `-v`, `--trace`, `--har` and `--record` see it (ADR-1379); a request's content is
  an `UploadRemainderStream`, a read-only window over the upload from its offset, so nothing of it is copied into memory.
  `ResumableUploadOutcome` makes
  the last response the transfer's. `RereadableUpload` gives the upload as a stream that can be sent again: a window over
  a seekable one, otherwise a copy in memory up to a limit and in a delete-on-close temporary file past it, ending with
  exit 26 when the upload cannot be read and 23 when the file cannot be written (ADR-1401). The hook's constructor takes
  how many resumptions to allow, the memory limit and what creates the spool file.
  With `-L`, a redirected `OPTIONS` or creation is given to curl's redirect follower, which calls the hook again at the
  target; `OPTIONS` goes before the upload is read. A 303, a redirected append or offset retrieval (exit 22) and a
  redirected creation of an upload that cannot be rewound (exit 65) fail, saying the upload was redirected (ADR-1480).

- `Fields/` holds one type per header field: `Ietf*Field` for draft-ietf-httpbis-resumable-upload's
  Structured Fields and `Tus*Field` for tus 1.0's, each with `Name`, `Format` and `TryParse`.
