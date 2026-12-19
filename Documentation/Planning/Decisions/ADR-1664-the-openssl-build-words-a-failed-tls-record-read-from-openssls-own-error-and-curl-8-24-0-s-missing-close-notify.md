# ADR-1664: The OpenSSL build words a failed TLS record from the error OpenSSL gave, and a missing close_notify as curl 8.24.0 does

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6910
- Decided by Claude under Stewart's delegation.
- Extends ADR-0221 and ADR-0965.

## Context

The outside fitness review of 2026-12-18 (STD-497, STD-502, STD-444) found five differences, measured here with
`curlimages/curl:8.24.0` (OpenSSL 3.5.10) against a TLS 1.3 mock server and `C:\Windows\System32\curl.exe` 8.23.0 (Schannel):

- A read that ends without `close_notify` prints `Unexpected TLS EOF (missing close_notify)` in curl 8.24.0 (HTTP/1.1 body cut
  short, HTTP/2 and a server that closes after the request alike); the handshake that ends the same way is still
  `error:0A000126:SSL routines::unexpected eof while reading`.
- A record after the handshake that decrypts under no key is `OpenSSL SSL_read: ...: error:0A000119:SSL routines::decryption failed
  or bad record mac, errno 0`; one declaring 0x4801 bytes is `error:0A000096:SSL routines::encrypted length too long`.
- During the handshake a record declaring 0x4801 bytes is `error:0A000092:SSL routines::data length too long`, the SSLv2-format header
  `80 03 00 00 00` is `error:0A0000F4:SSL routines::unexpected message`, and a warning `close_notify` is `error:00000000:lib(0)::reason(0)`.
- The Schannel build prints `SEC_E_DECRYPT_FAILURE (0x80090330)` with the system's text for the two records above, where a server's
  alert after the handshake stays `SEC_E_ILLEGAL_MESSAGE` (measured with `openssl s_server -Verify`).
- A `certificate_revoked` alert after the ClientHello is `CRYPT_E_REVOKED (0x80092010)`.

## Decision

- `TlsFailureMessages.OpenSslMissingCloseNotify` is curl 8.24.0's own line, with no OpenSSL version.
- `OpenSslAlertReadFailure` prints the OpenSSL error string `SslStream` carries in its exception chain on Linux (`error:...` as the
  innermost message), instead of guessing an alert from the client certificate; the guess stays for a chain without one. .NET's
  `packet length too long` (0A0000C6) becomes curl's `encrypted length too long` for a read and `data length too long` for a handshake.
- `OpenSslSslConnectError` maps an SSLv2-format first record (`ServerSslv2RecordException`) to `unexpected message`, a first record
  declaring more than 16384 bytes (`ServerRecordTooLongException`, named by `ConnectionStream.FirstRecordExceedsPlaintextLimit` because
  `SslStream` may report only the end of the stream) to `data length too long`, and `SSL_ERROR_ZERO_RETURN` to the empty error queue.
- The Schannel build names `SEC_E_DECRYPT_FAILURE` by itself on a read, and `CRYPT_E_REVOKED` when `SslStream` hands the alert over as its
  internal exception, whose message ends with the status as a signed decimal.

## Consequences

- Both builds' texts are pinned through the build flag the functions already take, so Windows runs the OpenSSL rows too.
- The OpenSSL rows were measured against curl; the exception shapes come from .NET 10 on Linux in a container, not from a full Curl
  run on Linux, and macOS (no OpenSSL string in its exceptions) keeps the old guess for a failed record.
- Schannel text for a malformed record on the hand-built route, and the `--cacert --ssl-no-revoke` variant of STD-444, share the code
  paths measured but were not run separately.
