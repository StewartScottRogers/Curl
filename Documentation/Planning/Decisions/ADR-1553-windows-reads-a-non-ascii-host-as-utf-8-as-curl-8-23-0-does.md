# ADR-1553: Windows reads a non-ASCII host as UTF-8, as curl 8.23.0's WinIDN build does (amends ADR-0939's Windows-1252 host rule)

- Status: Accepted
- Date: 2026-12-07
- Decided by Claude under Stewart's delegation (STD-334, STD-349, BL-6488).

## Context

CGR-059 made Windows read a host's bytes as Windows-1252, because Git for Windows curl 8.22.0 hands the name to the ANSI
`idn2_lookup_ul`. The target is curl 8.23.0 (ADR-1528), whose Windows build uses WinIDN. An outside fitness review (STD-334)
found Curl on Windows contacting `xn--b14cher-xwa2143e.localhost` for a host that curl 8.23.0 contacts as
`xn--bcher-kva.localhost`.

Measured with `C:\Windows\System32\curl.exe` 8.23.0 (Schannel, WinIDN) against loopback mocks on 2026-12-07, the `Host:` header of each:

| URL or `Location` | curl 8.23.0 |
| --- | --- |
| `http://bücher.localhost/` typed | `xn--bcher-kva.localhost` |
| `http://b%C3%BCcher.localhost/` | `xn--bcher-kva.localhost` |
| `http://%E2%82%AC.localhost/`, typed `€` | `xn--lzg.localhost` |
| `http://ｌｏｃａｌｈｏｓｔ/` (full-width) | `localhost` |
| `Location: http://b<C3 BC>cher.localhost/` (raw UTF-8), `€`, `b%C3%BCcher` | `xn--bcher-kva.localhost`, `xn--lzg.localhost`, `xn--bcher-kva.localhost` |
| `http://b%FCcher.localhost/` | exit 3, `URL using bad/illegal format or missing URL` |

## Decision

`CurlUrlHost` reads host bytes as UTF-8 on every platform: `HostAsWindows1252` is now off unless `ReadingHostAs(true)` turns it on,
which only tests do, to keep the 8.22.0 rule pinned. A UTF-8 escape or `Location` host therefore converts as the typed host does, and
the full-width characters of STD-349 (BL-6504) reach `CurlUrlHostNameMapping` as the characters they are and map to ASCII. The Linux and
macOS path, and a Unicode host typed on the command line, are unchanged.

## Consequences

A `Location` header holding a lone Latin-1 byte (`b<FC>cher`) is still followed to `xn--bcher-kva.localhost`; curl 8.23.0 on
Windows refuses it (exit 3). A header's bytes reach `CurlUrl` as Latin-1 characters, so it cannot tell that host from one typed on the
command line; this stays as it was off Windows. The Windows-1252 reading is kept only as a tested opt-in, so a later task may remove it.
