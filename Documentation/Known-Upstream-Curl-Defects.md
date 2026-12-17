# Known upstream curl defects

Places where C curl is plainly defective and Curl does the correct thing, so Curl deliberately does
not match curl (ADR-1611). Check this list before filing a task from a fitness review, gap finding
or audit conformance finding. When upstream fixes an entry, remove it: Curl then matches.

| Finding | Platform | curl (defect) | Curl (kept) | Evidence | Recorded |
| --- | --- | --- | --- | --- | --- |
| STD-321 (BL-6455, ADR-1549) | All | curl 8.22 and 8.23.0 write nothing for a custom `FETCH 1:* FLAGS` / `UID FETCH 1:* FLAGS`, exit 0 | Writes every untagged FETCH line, as curl 8.18 did | Silent data loss; upstream regression in `is_custom_fetch_listing` (`lib/imap.c`) | 2026-12-06 |
| STD-433 (fitness 2026-12-10T2143) | Windows | WinIDN accepts a label with a leading or trailing hyphen, or `--` in positions 3 and 4 (`-ü.example`, `ü-.example`, `ab--ü.example`), and sends its punycode | Refuses it with exit 3, as curl's libidn2 builds do on Linux and macOS (ADR-1607) | IDNA2008 (RFC 5891 §4.2.3.1) and UTS #46 CheckHyphens forbid these labels; `IdnToAscii` skips the check | 2026-12-10 |
| STD-448 (fitness 2026-12-10T2143) | Linux | `-v` labels the ServerHello of a TLS 1.2 connection `* TLSv1.3 (IN), TLS handshake, Server hello (2):` | Labels it `TLSv1.2`, the version the connection uses | OpenSSL's message callback reports the offered maximum, not the negotiated version; every following line says TLSv1.2 | 2026-12-10 |
| Surly book report, 2026-12-13 | All | With `-f --retry 3 --retry-max-time 5`, a 429 whose `Retry-After: 60` exceeds the maximum prints `curl: (22) The requested URL returned error: 429` and exits 0 | Exits 22, as `-f` without `--retry` does | Measured on Windows with curl 8.23.0 (Schannel) on 2026-12-13; the report measured exit 0 on 8.14.1 (Debian) and 8.22.0 too, and exit 22 on 8.24.0, so upstream has fixed it: remove this row when the targeted version is 8.24.0 or later | 2026-12-13 |
