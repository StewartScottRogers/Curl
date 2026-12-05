# ADR-1543: Dict, gopher, IMAP, MQTT, POP3, SMTP and FTP credentials send command-line text as UTF-8 on Windows, and `file://` escapes are read as UTF-8 (BL-6416)

- Status: Accepted
- Date: 2026-12-05
- Decision: Decided by Claude under Stewart's delegation (BL-6416, follow-up of ADR-1542)
- Supersedes: [ADR-0907](ADR-0907-gopher-dict-pop3-mqtt-send-command-line-text-in-the-ansi-code-page-on-windows.md),
  [ADR-0864](ADR-0864-file-url-escapes-are-read-in-the-ansi-code-page-on-windows-and-as-raw-bytes-elsewhere.md), and the
  Windows ANSI rows of the per-protocol command-line text of IMAP (CGR-025), SMTP (ADR-0135 section 6) and FTP credentials (BL-3855)

## Context

ADR-1542 made Curl a Unicode build on Windows, as Windows' own `C:\Windows\System32\curl.exe` 8.23.0 is, but left the
protocol libraries that picked the system ANSI code page under `OperatingSystem.IsWindows()`. Arguments now reach them as
real Unicode, so a character outside the code page went out as `?`.

Measured on 2026-12-05 with a PowerShell loopback listener against System32 curl 8.23.0 (every value below is what the
server received):

| Protocol and command line | Bytes received |
| --- | --- |
| `dict://127.0.0.1:P/d:日本` | `DEFINE ! \e6\97\a5\e6\9c\ac` (each UTF-8 byte escaped by dict) |
| `gopher://127.0.0.1:P/1/日本` | `2F E6 97 A5 E6 9C AC` |
| `-u é日:ü本 imap://...` | `LOGIN c3 a9 e6 97 a5 c3 bc e6 9c ac` |
| `-u é日:ü本 pop3://...` | `USER c3 a9 e6 97 a5`, `PASS c3 bc e6 9c ac` |
| `--mail-from 日@x.com --mail-rcpt é日@y.com smtp://...` | `MAIL FROM:<e6 97 a5@x.com>`, `RCPT TO:<c3 a9 e6 97 a5@y.com>` |
| `-u é日:ü本 ftp://...` | `USER c3 a9 e6 97 a5`, `PASS c3 bc e6 9c ac` |
| `mqtt://127.0.0.1:P/日本` | topic `e6 97 a5 e6 9c ac` |
| `file:///C:/.../%E6%97%A5%E6%9C%AC.txt` | opens `日本.txt` (exit 0); `%E9.txt`, a byte that is not UTF-8, exits 37 |

## Decision

1. `DictCommandLineText`, `GopherCommandLineText`, `ImapCommandLineText`, `MqttCommandLineText`, `Pop3CommandLineText` and
   `SmtpCommandLineText` are UTF-8 on every platform: `Platform` is `new(Encoding.UTF8)`, and the system-ANSI-code-page
   probing (`ForPlatform`, `ReadSystemAnsiCodePage`) is removed.
2. `FtpSession.CommandTextOfCredential` is UTF-8 keeping every byte (each surrogate U+DC80 to U+DCFF gives back its byte)
   on every platform.
3. `FileUrlPath` reads each run of `%XX` escapes through `RawBytePath.FromBytes` on every platform: UTF-8 text, a byte that
   is not UTF-8 kept raw, so Windows fails it with exit 37 as System32 curl does.

## Consequences

- Windows and Linux/macOS share one text model in these libraries; the per-platform tests collapse into one each, and the
  Windows-1252 cases that remain pass an injected encoding to the same code.
- Unicode file names in `file://` URLs open on Windows.
