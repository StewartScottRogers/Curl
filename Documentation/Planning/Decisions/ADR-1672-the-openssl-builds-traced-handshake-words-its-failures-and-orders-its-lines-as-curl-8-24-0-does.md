# ADR-1672: The OpenSSL build's traced handshake words its failures and orders its lines as curl 8.24.0 does

- Status: Accepted
- Date: 2026-12-19
- Task: BL-6911 (STD-434, STD-499; STD-512 was closed by ADR-1666)
- Decided by Claude under Stewart's delegation.

## Context

On Linux and macOS `-v` and `--trace` send the OpenSSL build's handshake to the hand-built client (ADR-0985), so it must say
what the `SslStream` route says without tracing, and trace what curl's OpenSSL traces. Measured with curl 8.24.0 on
OpenSSL 3.5.10 (`curlimages/curl:8.24.0`, 2026-12-19) by answering its ClientHello with fixed bytes:

- OpenSSL 3.5.10 words the alerts 10 to 47 `ssl/tls alert ...`; the table held `sslv3 alert ...` (OpenSSL 3.5.5).
- A reply with a record header of a major version other than 3 (an HTTP reply on a TLS port) is `wrong version number` and
  traces no alert; the hand-built client answered with an `unexpected_message` alert and reported it as the server's.
- A server that closes inside a record header, a record or a handshake message gets a `decode_error` alert traced
  (`TLSv1.3 (OUT), TLS alert, decode error (562)`) before `unexpected eof while reading`; one that closes between records,
  none.
- A record of an unknown content type, or application data, before the handshake ends is answered with `unexpected_message`,
  traced as TLS 1.2 without a header line for its record, with the error `unexpected message` (`0A0000F4`). A ServerHello
  with no body is answered with `decode_error` after the hello is traced, with the error `length mismatch` (`0A00009F`).
- The cipher selection lines are written when the connection is set up, before `ALPN: curl offers` and the ClientHello;
  `SSL Trust Anchors:` follows the hello. An alert sent in place of the hello has its record header traced before it, and
  its failure text is echoed after the trust anchors, before `closing connection`.

## Decision

- `TlsFailureMessages` names the alerts as OpenSSL 3.5.10 does, and words the failures the client finds itself (a record of
  another major version, an `unexpected_message` or `decode_error` it sent) by the error OpenSSL queues for them, not by the
  text of an alert a server sends. `Curl.Tls` reports whether a record named another major version
  (`TlsHandshakeFailure.ReceivedRecordOfAnotherMajorVersion`) and whether the transport closed inside a record or message
  (`ClosedInsideRecordOrMessage`).
- The hand-built trace reports the cipher selection as information lines ahead of the ALPN offer and holds the trust without
  them; the traced alerts the client sent of its own are held in place of their record headers, `unexpected_message` as
  TLS 1.2 at most. The Schannel build, which traces no messages, and the `SslStream` route are unchanged.
- Any own `decode_error` is worded `length mismatch`, the one reason measured; other reasons OpenSSL has for it are not
  measured and keep this text until one is.

## Consequences

- `-v` shows the same error text as an untraced run for every case above, and the trace order of curl 8.24.0.
- The SSL_read text for a server's alert (`OpenSSL SSL_read: OpenSSL/3.5.5: ...`) now carries the same alert names.
