# ADR-1895: a TLS handshake the client ends itself reads as curl's TLS library leaves it

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1868

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7282.

## Context

Measured on 2026-12-24 with curl 8.24.0 against a server on the same computer that makes one fault at a time: curl's static Linux build
(OpenSSL 4.1.1), Debian's (OpenSSL 3.6.5), and curl's Windows build (LibreSSL 4.4.1). Over TCP on Windows the reference is the Schannel build.

**HTTP/3** (`--http3-only --cacert`). Exit 60 is `Failed to connect to <host>:<port> after N ms: SSL peer certificate or SSH remote key was not
OK`, exit 56 the same line ending `Failure when receiving data from the peer`. `-v` gives no reason and `%{ssl_verify_result}` is 1.

| The server | curl |
|---|---|
| signs wrongly, sends a wrong Finished, a cut-off EncryptedExtensions, no certificate, one that cannot be read, another suite, scheme or ALPN protocol, no TLS 1.3, a message out of turn, an extension twice, `key_share` in EncryptedExtensions | 60 |
| sends undecodable transport parameters, or ones with a wrong connection ID or version | 56 |
| sends no transport parameters | 56 (Debian 60) |
| sends an extension the TLS library does not know | accepted |
| sends one it knows, unasked | 60; LibreSSL knows fewer, so it accepts `early_data` or `signed_certificate_timestamp` |
| sends a `status_request` beside any certificate that is not framed as a `CertificateStatus`, asked for or not | 60 |
| chooses no ALPN protocol | accepted |

The extensions each library knows were found by sending 67 types, in EncryptedExtensions and beside the certificate.

**TCP on Linux**, TLS 1.3, both curl builds alike:

| The server | without `--cert-status` | with it |
|---|---|---|
| staples any response | 35, `error:0A0000D9:SSL routines::unsolicited extension`, with `-k` too | judged as before |
| staples bytes that are no `OCSPResponse` | the same | 35, OpenSSL's ASN.1 error for them |
| staples an empty response | the same | 35, `error:0A0000F0:SSL routines::bad packet` |
| sends an extension OpenSSL does not know | accepted | accepted |
| sends another it knows beside the certificate, asked for or not | 35, `error:0A00006E:SSL routines::bad extension` | the same |

**TCP on Windows**: the Schannel build accepts every one of these, with and without `--cert-status`, and so did Curl.

Curl ended the HTTP/3 cases with exit 35 or 7 and words of its own.

## Decision

- Over QUIC every TLS failure that is not the verifier's is exit 60 with no reason, and refused or missing transport parameters are exit 56
  with none (`QuicHandshakeFailures`). The CONNECTION_CLOSE codes stay as they were.
- `Tls13ClientSettings.RecognisedExtensions` names the extensions the matched library knows, and one outside it is passed over. That checks no
  less than curl does: the extension changes nothing. `RecognisedTlsExtensions` holds the two measured lists.
- An extension the client knows, in EncryptedExtensions or beside a certificate where RFC 8446 section 4.2 does not specify it, is refused even
  when it was offered: Curl took `extended_master_secret`, `ec_point_formats` and others there.
- The Windows build over QUIC, which passes over a staple it did not ask for (ADR-1868), checks that it is framed as one first, as LibreSSL does.
- The hand-built client over TCP does the same in the OpenSSL build, and words an unasked or undecodable staple as OpenSSL does.
- A server that chooses no ALPN protocol is still refused, now with exit 60: RFC 9001 section 8.1 requires it
  (`Documentation/Known-Upstream-Curl-Defects.md`).

## Consequences

- Every TCP connection off Windows refuses a staple it did not ask for, because each runs on the hand-built client (ADR-1878). `SslStream` on
  Linux asks for one itself and could not have told.
- An extension the client does not know in the ServerHello is refused, as OpenSSL 4.1.1 does; OpenSSL 3.6.5 and LibreSSL accept it.
- Not measured: TLS 1.2 over TCP. The hand-built client in the Schannel build refuses an unknown extension as before.
- A good response with bytes after it is still exit 91 (BL-7284).
