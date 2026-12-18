---
id: BL-6827
title: A MIME callback part with a known size that ends early is a read error, as curl 8.24.0
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Core/Curl.Core.UnitLibrary/Multipart/ConcatenatedReadStream.cs, Transfer/Core/Curl.Core.UnitTests/Multipart/ConcatenatedReadStreamCallbackSizeTests.cs]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6827 — A MIME callback part with a known size that ends early is a read error, as curl 8.24.0

## Goal

A MIME callback part (curl_mime_data_cb, CURLFORM_STREAM) with a known size is read no further than that size, and one that ends before it fails the transfer with exit 26, as curl 8.24.0.

## Context

Found by BL-6822, which fixed only file parts. curl 8.24.0 lib/mime.c read_part_content (cb5c3c124f) bounds the buffer of every part kind with a known datasize to datasize - offset, and answers READ_ERROR when a read gives 0 while offset < datasize. So a callback giving more than the declared size is never asked for more (the extra is not sent), and one that ends early is CURLE_READ_ERROR. Curl: ConcatenatedReadStream only uses callbackLengths to pass a segment once it has given its size; it neither limits nor fails a callback segment. Read from the code, not run.

## Acceptance criteria

- [x] A test in Curl.Core.UnitTests (ConcatenatedReadStreamCallbackSizeTests.cs) shows a callback segment with a known size that gives more yields exactly the declared bytes.
- [x] A test shows a callback segment that ends before its known size fails with RequestBodyReadFailedException (exit 26), sync and async, and gives the bytes before it first.
- [x] Measure-CodeQuality on Curl.Core.UnitLibrary reports no ConcatenatedReadStream member outside the gates, dotnet build is clean and the fast tests of Core and Conformance are green.

## Notes

Confirmed against curl-8_24_0 lib/mime.c: read_part_content bounds every read to datasize - offset (more than declared is never read or sent) and a 0 read before datasize is READ_ERROR. Fixed in ConcatenatedReadStream: DeclaredLength covers callback segments as well as files. Measured from Curl.Core.UnitTests: 0 failing members; Core and Conformance fast tests green.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: 8abaa1b5 556a6a21 dc740dc2.
- 2026-12-16: Doing -> Done. A MIME callback part with a known size is bounded to it and a short one fails with exit 26
