# ADR-1600 — The hand-built client chooses the automatic client certificate at the CertificateRequest

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6614
- Amends: ADR-0191 (which certificate `--ssl-auto-client-cert` presents)
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review (STD-403) found that on Windows `--ssl-auto-client-cert` on the
hand-built TLS route (`--cacert`, `--curves`, `--proxy-cacert`) presented the first qualifying
certificate of `CurrentUser\MY` to a server whose CertificateRequest named only CAs that certificate
does not chain to. curl 8.23.0's Schannel build sends no certificate there: Schannel's automatic
credential offers only a certificate whose chain reaches an authority the request names, and the
server then ends the handshake. The SslStream route already chose that way (BL-6423); the hand-built
route picked its certificate with `AutomaticClientCertificate.Choose` before a byte was sent.

## Decision

- `Curl.Tls` gains `TlsClientCertificateChooser`, a `ClientCertificateChooser` on
  `Tls13ClientSettings` and `Tls12ClientSettings`. When set, the handshake calls it with the DER
  distinguished names the CertificateRequest names (TLS 1.3's `certificate_authorities` extension,
  TLS 1.2's `certificate_authorities` list; none when absent) and presents its answer in place of
  `ClientCertificate`; `null` sends an empty Certificate. A malformed TLS 1.3
  `certificate_authorities` is a `decode_error`, as RFC 8446 decoding is elsewhere.
- In the Schannel build, `HandBuiltTlsProvider` keeps every qualifying store certificate
  (`AutomaticClientCertificate.ChooseAll`) in an `AutomaticClientCertificateChoice`, which answers with
  the first certificate whose chain, or own issuer, matches a named authority, or the first of all when
  none is named. It is disposed with the connection, or when the handshake fails. Direct and HTTPS-proxy
  connections share this path.
- The hand-built route compares the encoded names byte for byte
  (`AutomaticClientCertificate.IsAcceptedByEncodedNames`), as Schannel
  matches its issuer list, rather than decoding them to text: a name that does not decode never
  throws, and the result is the same on every platform. The SslStream route keeps comparing the text
  names SslStream hands its callback.
- The OpenSSL build keeps ADR-0191's choice, made before the handshake.
