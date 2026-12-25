---
id: BL-6822
title: Fix a MIME file part so its read stops at the declared size, a premature end and a read error fail the transfer, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart/ConcatenatedReadStream.cs, Transfer/Core/Curl.Core.UnitTests/Multipart/ConcatenatedReadStreamFileSizeTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6822 — Fix a MIME file part so its read stops at the declared size, a premature end and a read error fail the transfer, as curl 8.24.0

## Goal

A MIME file part never sends more than the size it declared, and a file that ends early or cannot be read fails the transfer, as curl 8.24.0.

## Context

Found by BL-6788 (curl 8.24.0 fixes). Three changes to `lib/mime.c`, upstream unit3227:

- `mime: limit reads to the declared part size [375]` (d5ec024cf2): a file that grew after `curl_mime_filedata` read its size sends only the declared bytes.
- `mime: report premature EOF in part data [379]` (cb5c3c124f): a file that shrank gives a read error, not a shorter part.
- `mime: propagate file read errors [337]` (e54fc88a66): a failed `fread` is a read error, not end of data.

Curl: a callback part is bounded (`ConcatenatedReadStream` takes `callbackLengths`, `Transfer/Core/Curl.Core.UnitLibrary/Multipart/ConcatenatedReadStream.cs`) but a file segment is a `FileStream` read to its current end (`IsFileAtItsEnd` compares `Position` with the current `Length`), so a file that grew sends extra bytes beyond the `Content-Length` computed earlier, and one that shrank sends a short body with no error. Not run: read from the code; the race is rare but the declared length is already on the wire.

## Acceptance criteria

- [x] A test in `Curl.Core.UnitTests` (`ConcatenatedReadStreamFileSizeTests.cs`) shows a file segment whose file grew after the length was taken yields exactly the declared bytes and then the end of the stream.
- [x] A test shows a file segment whose file shrank fails with a read error (the transfer maps it to `CURLE_READ_ERROR`, 26) and a read that throws `IOException` is the same error, never an end of data.
- [x] `powershell -NoProfile -File Measure-CodeQuality.ps1` on the changed libraries reports no member outside the four gates, `dotnet build` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Checked in BL-6788 and already in: `curl_mime_headers` ownership [85dbcf59db] (the headers are copied) and `mime: validate subparts before freeing the part's content [319]` (`ManagedMimePartBuilder.SetSubParts` and `CurlMimePart.SetSubParts` free the old content only after the checks pass).

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 530bb4d0 9759d789 b65a25f1.

Fixed in ConcatenatedReadStream: a seeking file segment declares its size when the stream is made (as datasize), a read is bounded to what is left of it, a file that gives nothing before it reaches it, and a failed file read, throw RequestBodyReadFailedException (exit 26) which the HTTP writer reports instead of treating as end of data. Console's FormFileSizedBeforeTraceTests stand-in handler now maps that exception as the real handler does. Measured from Curl.Core.UnitTests only: no ConcatenatedReadStream member outside the gates. Callback parts with a known size that end early are not changed here.
- 2026-12-16: Doing -> Done. A MIME file part reads no further than its declared size and a short or unreadable file fails with exit 26
