---
id: BL-7709
title: Convert line endings for -B on SMTP, IMAP, RTSP and TFTP uploads where curl does
priority: Low
assignee: Claude
pipeline: direct
depends-on: []
touches: [Original/Protocols/Smtp, Original/Protocols/Imap, Original/Protocols/Rtsp, Original/Protocols/Tftp]
requirement: none
created: 2027-01-01
completed: 2027-01-01
---
# BL-7709 — Convert line endings for -B on SMTP, IMAP, RTSP and TFTP uploads where curl does

## Goal

-B on these protocols sends the bytes curl 8.24.0 sends on Linux.

## Context

Found while fixing BL-7705 (read only, not measured): curl off Windows treats -B as --crlf for uploads; HTTP, File, FTP and SFTP do, while SMTP, IMAP, RTSP and TFTP read ConvertLineEndings alone.

## Acceptance criteria

- [x] Each protocol is measured against curl on Linux and has a unit test for what curl does with -B.

## Notes

Measured with curl 8.24.0 on Linux (docker image `curlimages/curl:8.24.0`; RTSP through a small C caller of its libcurl, as the tool sends no RTSP body), upload `one\ntwo\r\nthree\n`:

- SMTP: `-B` sends `one\r\ntwo\r\nthree\r\n`, `SIZE=15` (the unconverted length).
- IMAP: `-B` with a non-empty upload is exit 25 `Cannot APPEND with unknown input file size`, also with no mailbox in the URL; an empty file is appended; `--crlf -B` keeps the `--crlf` message.
- TFTP: `-B` and `;mode=netascii` both convert; `-B` with `;mode=octet` does not; `tsize` stays 15.
- RTSP (`CURLOPT_TRANSFERTEXT`): ANNOUNCE and SET_PARAMETER bodies are converted under the unconverted `Content-Length`, nothing refused; `CURLOPT_CRLF` still refuses.

Each handler converts off Windows (`ConvertsAsciiUploads`). No ADR: it matches the platform's curl. Tests: `SmtpUseAsciiUploadLineEndingTests`, `ImapUseAsciiAppendTests`, `TftpUseAsciiUploadLineEndingTests`, `RtspUseAsciiUploadLineEndingTests` (both platform branches).

Not yet pushed to `work/dark-factory` (2027-01-01): the commit is on `lane-work/lane-2`. Done locally: `-warnaserror` builds and fast tests of the four UnitTests projects (Smtp 571, Imap 706, Rtsp 497, Tftp 351 passed, 0 failed), `dotnet format --verify-no-changes` on all eight projects, quality gates of Tftp (0 failing members). The gate results for Smtp, Imap and Rtsp were cut off from the local output, and CI run 53198975506 (`lane-check/lane-2`) was still queued after 2 hours. Next: when that run passes, or a new `Test-LaneOnGitHub.ps1` run does, rebase and push.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 65613f39.
- 2027-01-01: Doing -> Done. CI run 53230970622 passed
