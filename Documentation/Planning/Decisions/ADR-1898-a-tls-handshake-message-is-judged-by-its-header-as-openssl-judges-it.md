# ADR-1898: a TLS handshake message is judged by its header, as OpenSSL judges it

- **Status:** Accepted
- **Date:** 2026-12-24

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7327.

## Context

The hand-built TLS client read any handshake message whole, up to the 16 MB its 24-bit length can name, before it looked at it. Measured on
2026-12-24 on Linux against a server on the same computer that sends a message of the limit, and then only the header of one a byte longer:
curl 8.24.0 (`i81b4u/byo-curl:8.24.0-2026121601`, OpenSSL 4.1.1) with `-k`, over TLS 1.2 and TLS 1.3.

| Message | Longest body curl reads |
|---|---|
| ServerHello | 65,607 |
| EncryptedExtensions | 20,000 |
| Certificate, ServerKeyExchange, CertificateRequest (also after the handshake) | 102,400 |
| CertificateVerify | 65,539 |
| CertificateStatus | 16,384 |
| NewSessionTicket, TLS 1.3 | 131,338 |
| NewSessionTicket, TLS 1.2 (`openssl s_client` 3.5.9, 3.6.5 and 4.0.3: curl asks for none) | 65,541 |
| CompressedCertificate, and the length it declares for the Certificate inside (Debian's and Fedora's curl: curl's own build offers no compression) | 102,400 |
| Finished | 64 |
| KeyUpdate | 1 |
| ServerHelloDone, and a HelloRequest once connected | 0 |

A longer one ends the handshake at once with exit 35, `TLS connect error: error:0A000098:SSL routines::excessive message size`, or once connected
with exit 56, `OpenSSL SSL_read: ...excessive message size, errno 0`; the client sends `illegal_parameter`. A message that may not come at that
point is `unexpected message` from its header too, however long, and so is a HelloRequest with a body during a handshake. A certificate
with bytes after its DER, the server's own or an issuer's, is exit 35, `error:0A000087:SSL routines::cert length mismatch`, with a `decode_error` alert.

Over HTTP/3 both builds of curl 8.24.0 end every handshake whose messages pass about 64 KB, so no longer Certificate reaches the TLS library's
own limit there, which is 256 KB in LibreSSL.

## Decision

- `HandshakeMessageLimits` holds the lengths. Each handshake and connected stream gives `HandshakeMessageReader` a judge of the header, so a
  message out of place or too long is refused before its body is waited for or held.
- The failure says it was refused by its header (`MessageRefusedByHeader`), and `TlsFailureMessages` words it as OpenSSL does.
- The limits hold in every build and over QUIC. They refuse nothing there that curl accepts.
- `CertificateDer` refuses a certificate followed by other bytes, with `-k` too.

## Consequences

- A server can make a connection hold at most about 131 KB of one unfinished handshake message.
- `-v` does not trace a message refused by its header, as in curl.
- The public `HandshakeMessageReader.Read` still reads any length: test servers and tools use it.
- What curl says for a message within its limit that is wrong inside, such as `bad length` or `wrong curve`, was not matched here.
