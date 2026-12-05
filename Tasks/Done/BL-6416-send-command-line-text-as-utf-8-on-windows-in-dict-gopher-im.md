---
id: BL-6416
title: Send command-line text as UTF-8 on Windows in dict, gopher, imap, mqtt, pop3, smtp, FTP credentials and file:// escapes (ADR-1542 follow-up)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: [BL-6384]
touches: [Original/Protocols/Dict/Curl.Original.Protocol.Dict.UnitLibrary, Original/Protocols/Gopher/Curl.Original.Protocol.Gopher.UnitLibrary, Original/Protocols/Imap/Curl.Original.Protocol.Imap.UnitLibrary, Original/Protocols/Mqtt/Curl.Original.Protocol.Mqtt.UnitLibrary, Original/Protocols/Pop3/Curl.Original.Protocol.Pop3.UnitLibrary, Original/Protocols/Smtp/Curl.Original.Protocol.Smtp.UnitLibrary, Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitLibrary/FtpSession.cs, Original/Protocols/File/Curl.Original.Protocol.File.UnitLibrary/FileUrlPath.cs]
requirement: none
created: 2026-12-04
completed: 2026-12-05
---
# BL-6416 — Send command-line text as UTF-8 on Windows in dict, gopher, imap, mqtt, pop3, smtp, FTP credentials and file:// escapes (ADR-1542 follow-up)

## Goal

On Windows, dict, gopher, imap, mqtt, pop3 and smtp send command-line text, FTP sends credentials, and file:// reads valid-UTF-8 escapes as UTF-8, as Windows' own curl 8.23.0 (a Unicode build) does, instead of through the ANSI code page.

## Context

ADR-1542 (BL-6384) made Windows read the command line as Unicode and send it as UTF-8 in the parser, the hosts, HTTP credentials and -w, but left these protocol libraries on their own Windows ANSI choice: each `*CommandLineText.Platform` that picks the ANSI code page under `OperatingSystem.IsWindows()` (ADR-0907), `FtpSession.CommandTextOfCredential`, and `FileUrlPath.EscapedBytesReaderFor` (ADR-0864). Since arguments now reach them as real Unicode, a character outside the code page goes out as `?`. Measure System32 curl first (`Record-CurlExchange.ps1 -Curl C:WindowsSystem32rl.exe`, e.g. `dict://127.0.0.1:P/d:日本`, `-u é:日 ftp://...`, `file:///C:/tmp/%E6%97%A5.txt`), then supersede ADR-0907 and ADR-0864 where they differ.

## Acceptance criteria

- [x] Each listed library sends the UTF-8 bytes System32 curl 8.23.0 sends for a non-ASCII value on Windows, pinned by a focused platform-neutral test in its own `.UnitTests`.
- [x] ADR-0907 and ADR-0864 carry a status line naming the ADR that supersedes them, or the measurement shows they still hold.
- [x] Build clean; fast tests green; the changed libraries meet the quality gates.

## Notes

## Log

- 2026-12-05: Measured System32 curl 8.23.0 with a PowerShell loopback listener: dict, gopher, imap, pop3, smtp, ftp, mqtt and file:// escapes all send UTF-8 (hex in ADR-1543). Built Curl.Console matches byte for byte after the change (dict, gopher, imap, smtp, ftp, mqtt, pop3, and file://%E6%97%A5%E6%9C%AC.txt opens, %E9.txt exits 37, both as System32). Found POP3 USER/PASS/APOP also sent Latin-1 `?` for non-Latin-1 credentials: fixed too through Pop3CommandLineText.ToWire. Decided in ADR-1543, which supersedes ADR-0907 and ADR-0864. Quality: 0 failing for Dict, Gopher, Imap, Mqtt, Pop3, Smtp, Ftp and File libraries.

- 2026-12-04: Created.
- 2026-12-05: Backlog -> Doing. Criteria at claim: e7520999 2aacac01 e141652d.
- 2026-12-05: Doing -> Done. dict, gopher, imap, mqtt, pop3, smtp, FTP credentials and file:// escapes send UTF-8 on Windows as System32 curl 8.23.0 does
