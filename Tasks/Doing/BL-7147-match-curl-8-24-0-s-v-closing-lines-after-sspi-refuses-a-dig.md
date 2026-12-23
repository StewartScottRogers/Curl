---
id: BL-7147
title: Match curl 8.24.0's -v closing lines after SSPI refuses a Digest challenge, and bracket IPv6 hosts in the other protocols' left-intact line
priority: Low
assignee: Claude
pipeline: feature
depends-on: []
touches: [Original/Protocols/Http/Curl.Original.Protocol.Http.UnitLibrary/HttpProtocolHandler.ConnectionEnd.cs, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpTransferMessages.cs, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary/ImapInfoLines.cs, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary/Pop3ConnectionInfoLines.cs, Original/Protocols/Rtsp/Curl.Original.Protocol.Rtsp.UnitLibrary/RtspVerboseLines.cs, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary/SmtpConnectionInfoLines.cs]
requirement: none
created: 2026-12-23
completed:
---
# BL-7147 — Match curl 8.24.0's -v closing lines after SSPI refuses a Digest challenge, and bracket IPv6 hosts in the other protocols' left-intact line

## Goal

The -v output after a refused Digest challenge, and the left-intact line for an IPv6 host outside HTTP, match curl 8.24.0.

## Context

Found while doing BL-7044. Measured on 2026-12-23 against the official curl 8.24.0 Windows build: after SSPI refuses a
Digest challenge of an origin or forward-proxy 401/407 (`--digest`, `--proxy-digest` without `-p`), curl ends with
`Connection #0 to host ... left intact`; Curl writes `closing connection #0`. For the forward proxy curl also writes
`Ignoring the response-body`, `setting size while ignoring`, `left intact`, `Issue another request` and `Reusing`
lines before the `schannel:` line, which Curl omits.
Read, not measured: the FTP, IMAP, POP3, RTSP and SMTP left-intact lines do not bracket an IPv6 host; measure curl first.

## Acceptance criteria

- [ ] The origin and forward-proxy refusals write curl 8.24.0's closing -v lines, pinned by a focused unit test.
- [ ] Each protocol's left-intact line for an IPv6 host matches what curl 8.24.0 writes, pinned by a focused unit test.

## Notes

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: cda20c3d f3ff41f7.
