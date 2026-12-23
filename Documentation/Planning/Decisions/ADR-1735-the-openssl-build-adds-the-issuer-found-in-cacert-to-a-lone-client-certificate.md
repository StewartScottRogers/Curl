# ADR-1735: The OpenSSL build adds the issuer found in --cacert to a lone client certificate

- Status: Accepted
- Date: 2026-12-22
- Decision: Decided by Claude under Stewart's delegation (BL-7064)
- Relates to: [ADR-1676](ADR-1676-the-openssl-build-sends-every-certificate-of-the-cert-file.md), [ADR-1734](ADR-1734-the-openssl-build-holds-the-client-certificate-to-openssls-security-level.md)

## Context

Measured on 2026-12-22 with curl 8.24.0 on OpenSSL 4.1.1 (Linux) against `openssl s_server`, over TLS 1.2 and 1.3.

**The issuer.** When `--cert` holds one certificate, curl sends it with the certificate that issued it if `--cacert` or `--capath` lists that
one, a root included, and nothing above it. An expired issuer and one that is not a CA are sent too. Nothing is added:

- under `-k`,
- when the file holds a further certificate, or the certificate is self-signed,
- when the issuer is not listed, or the listed certificate of that name has another key.

An added issuer whose key is below the security level ends the handshake with exit 35,
`TLS connect error: error:0A00018D:SSL routines::ca key too small`. A SHA-1 signed one is sent.

**A malformed block.** A certificate block that does not load gives exit 58 with the PEM text and OpenSSL's error, the same for the first,
second or third block:

| Block | OpenSSL error |
|---|---|
| Not base64 | `error:04800064:PEM routines::bad base64 decode` |
| No END line, or one with another label | `error:04800066:PEM routines::bad end line` |
| No contents | `error:00000000:lib(0)::reason(0)` |
| A blank line after some of the base64 | `error:0480006B:PEM routines::not proc type` |
| DER that is not a certificate | `error:068000A8:asn1 encoding routines::wrong tag` |
| A DER header cut short | `error:0680007B:asn1 encoding routines::header too long` |
| A DER element longer than what holds it | `error:0680009B:asn1 encoding routines::too long` |
| An empty SEQUENCE | `error:06800079:asn1 encoding routines::field missing` |
| Zero octets where an element should start | `error:0680009F:asn1 encoding routines::unexpected eoc` |

Blocks of other labels, a further `TRUSTED CERTIFICATE` and text between blocks are passed over, but a block of any label must be base64.

## Decision

- `ClientCertificateIssuer` completes a lone certificate from the `--cacert` and `--capath` anchors before the handshake, and sets
  `TlsClientCertificate.IsChainRefused` when the issuer's key is below the level.
- `PemClientCertificateChain` reads the file block by block, and `CertificateFramingError` names the first framing fault of the DER.
- Neither applies to the Schannel build.

## Consequences

- OpenSSL gives further errors for damage inside a well-framed certificate, such as
  `error:03000072:digital envelope routines::decode error` for a key it cannot decode. Curl answers `wrong tag` for what .NET cannot load
  and accepts what .NET can, so the text, and for some damage the exit code, still differ there.
- curl takes the issuer from its default trust store too (measured with a replaced `/etc/ssl/certs`); Curl does not yet (BL-7118).
- What curl does over HTTP/3 was not measured. Curl adds nothing there.
