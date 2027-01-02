# ADR-2057: A handler that runs its own QUIC handshake keeps to the TLS options, as `--http3` reads them

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7721, fitness findings EXT-352 and EXT-353)

## Context

`webtransport://` and `dns://` with `--dns-transport quic` run `Curl.Quic`'s handshake themselves and took from `ITlsProvider`
only the verdict on the server's chain. `--tls-max 1.2`, `--tls13-ciphers`, `--curves` and `--cert` were ignored, the fault ADR-2054 fixed
for `coaps`. curl has neither scheme; the QUIC handshake it has is `--http3`'s.

## Decision

`ITlsProvider.TermsOfOwnQuicHandshake` gives the same kind of terms as `TermsOfOwnTls12Handshake`, now named
`OwnHandshakeTerms` with an `IOwnHandshakeClientCertificate`. Both handlers ask before they resolve the host or send anything,
and run the handshake through `QuicHandshakeUnderTerms`.

- **The options are read as `--http3` reads them**, by the code `QuicDialer` uses (`QuicTlsOptions`). curl's QUIC runs on the
  OpenSSL API in both builds (ADR-0290), so on Windows too `--ciphers` and `--tls13-ciphers` take OpenSSL's names and `--cert`
  a PEM file, and Windows' own settings for Schannel do not apply.
- **Version.** A ceiling below TLS 1.3 is exit 35.
- **Ciphers.** The suites offered are those the lists leave of the four QUIC can protect packets with. A list that leaves none
  is exit 59.
- **Curves.** `--curves` replaces the groups offered, read by LibreSSL's rules on Windows and OpenSSL's elsewhere. A list the
  build refuses is exit 59, and a curve LibreSSL cannot make a key share for exit 55, both as `--http3` gives them.
- **Client certificate.** One that does not load is exit 58. It is sent, with a CertificateVerify, when the server asks for
  one; when it fits none of the server's signature schemes the transfer ends with exit 58, as in ADR-2054.
- **`--dns-over-quic` is left as it is.** It looks names up for a transfer, and like `--dns-over-tls` and `--doh-url` takes only
  the trust settings of the transfer (ADR-1810): a `--cert` or `--tls-max` is meant for the transfer's server.

## Consequences

`--engine` and the signature algorithms of the system's `openssl.cnf` are not part of the terms yet, and the certificate goes without an issuer found in `--cacert`, which
`--http3` adds in the OpenSSL build (ADR-1735).
