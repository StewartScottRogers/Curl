# ADR-1850: A -J name taken from Location is read as UTF-8, as a Content-Disposition name is (BL-7173)

- Status: Accepted
- Date: 2026-12-23
- Amended: 2026-12-27 (BL-7498), see the end
- Decision: Decided by Claude under Stewart's delegation (BL-7173, fitness finding STD-609)

## Context

Curl read the `Location` line as Latin-1, so `Location: /été.txt` sent as UTF-8 was saved as `Ã©tÃ©.txt` on Linux
and on Windows. A `Content-Disposition` name is already read as UTF-8 on every platform, keeping each byte outside a
valid sequence as a raw byte (ADR-0977, ADR-1542).

Measured on Windows on 2026-12-23 with `Record-CurlExchange.ps1`, `-sS -LOJ`, the `302` naming the file:

| `Location` name bytes | curl 8.24.0 (mingw, LibreSSL, not Unicode) | System32 curl 8.23.0 (Schannel, Unicode) |
| --- | --- | --- |
| UTF-8 of `été` | `Ã©tÃ©.txt` | `été.txt` |
| `a` 80 9F | `a€Ÿ.txt` | exit 23 |
| `a` 81 | `a` U+0081 `.txt` | exit 23 |
| `caf` E9 | `café.txt` | exit 23 |

STD-609 reports that curl keeps the raw bytes on Linux.

## Decision

The name's bytes are read in the same encoding as a `Content-Disposition` name, on every platform: there is one rule
and no platform branch. Off Windows the file gets the header's bytes. On Windows a UTF-8 name is the one System32
curl, the platform's curl (ADR-1542), gives.

## Consequences

- On Windows a byte outside a valid UTF-8 sequence stays a surrogate escape, as for `Content-Disposition` (ADR-1542),
  where System32 curl exits 23 and the mingw 8.24.0 build reads it in the ANSI code page. STD-609's Windows note
  (`a€Ÿ.txt`) is the mingw answer and is not matched.
- Bytes 80 to 9F are no longer dropped from the name.

## Alternatives considered

- Read `Location` in the ANSI code page on Windows, as the mingw build does. Rejected: it garbles a UTF-8 name, which
  the platform's curl does not, and would differ from `Content-Disposition`.

## Amendment of 2026-12-27 (BL-7498): a name that is not valid UTF-8, on Windows

The surrogate escapes made a file name that many tools cannot open (STD-609). Measured on 2026-12-27 on Windows with
code page 1252: the official build of curl 8.24.0 and the Schannel build of Git for Windows 2.98.0-rc2 both read the
whole name in the ANSI code page, for `Location` and for `Content-Disposition`: `a` 80 9F gives `a€Ÿ.txt`, `b` E9
gives `bé.txt`, `m` C3 A9 E9 gives `mÃ©é.txt`.

So on Windows a name that is not valid UTF-8 as a whole is read in the machine's ANSI code page
(`WindowsAnsiCodePage`), for both headers, which replaces ADR-1574's exit 23. A valid UTF-8 name is still read as
UTF-8, where the 8.24.0 builds give `Ã©` for `é`: that part of the decision stands. A name with a character such as
U+1F480, whose UTF-16 form ends in the escapes' range, is no longer refused. Linux and macOS keep the raw bytes.
