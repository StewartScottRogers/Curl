# Known upstream curl defects

Places where C curl is plainly defective and Curl does the correct thing, so Curl deliberately does
not match curl (ADR-1611). Check this list before filing a task from a fitness review, gap finding
or audit conformance finding. When upstream fixes an entry, remove it: Curl then matches.

| Finding | Platform | curl (defect) | Curl (kept) | Evidence | Recorded |
| --- | --- | --- | --- | --- | --- |
| STD-321 (BL-6455, ADR-1549) | All | curl 8.22 and 8.23.0 write nothing for a custom `FETCH 1:* FLAGS` / `UID FETCH 1:* FLAGS`, exit 0 | Writes every untagged FETCH line, as curl 8.18 did | Silent data loss; upstream regression in `is_custom_fetch_listing` (`lib/imap.c`) | 2026-12-06 |
| STD-433 (fitness 2026-12-10T2143) | Windows | WinIDN accepts a label with a leading or trailing hyphen, or `--` in positions 3 and 4 (`-ü.example`, `ü-.example`, `ab--ü.example`), and sends its punycode | Refuses it with exit 3, as curl's libidn2 builds do on Linux and macOS (ADR-1607) | IDNA2008 (RFC 5891 §4.2.3.1) and UTS #46 CheckHyphens forbid these labels; `IdnToAscii` skips the check | 2026-12-10 |
| STD-448 (fitness 2026-12-10T2143) | Linux | `-v` labels the ServerHello of a TLS 1.2 connection `* TLSv1.3 (IN), TLS handshake, Server hello (2):` | Labels it `TLSv1.2`, the version the connection uses | OpenSSL's message callback reports the offered maximum, not the negotiated version; every following line says TLSv1.2 | 2026-12-10 |
| Found in BL-6979 (ADR-1686) | All | Through `--proxy-http2`, curl 8.24.0 does not notice END_STREAM on the CONNECT stream, so a response that ends with the connection waits until `-m`, exit 28 | Ends the data there, as with an HTTP/1.1 tunnel | RFC 9113 §8.5 makes END_STREAM on a CONNECT stream the target's FIN; measured against a mock h2 proxy on Windows and Linux | 2026-12-22 |
| STD-546 (BL-7019), its HTTP-options row | All | curl 8.24.0 ignores HTTP-only options (`-L`, `--compressed`, `-b`, `-c`, `--http1.0`) on an `ipfs://` or `ipns://` URL, although it fetches it over HTTP | Applies them to the gateway request | `url_proto_and_rewrite` names the protocol `ipfs`/`ipns` after the rewrite, so `src/config2setopts.c` `http_setopts` returns before setting them (read in the 8.24.0 source) | 2026-12-22 |
| Found in BL-7013 (STD-540) | All | curl 8.24.0's official Windows build ends an HTTP/3 stream that closes after a `103` alone with exit 56, `ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE` | Exit 95, `HTTP/3 stream 0 was closed cleanly, but before getting all response header fields, treated as error` | An internal library callback failure reaches the user as a receive error; curl has that message for the case. Measured against a mock HTTP/3 origin | 2026-12-22 |
