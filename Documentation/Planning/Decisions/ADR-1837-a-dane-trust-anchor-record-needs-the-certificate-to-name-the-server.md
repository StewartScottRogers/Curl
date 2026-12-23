# ADR-1837: A DANE trust anchor record needs the certificate to name the server

- Status: Accepted
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7242)
- Amends: [ADR-1803](ADR-1803-a-dane-trust-anchor-record-matches-only-a-certificate-that-issued-the-servers.md) and the last consequence of [ADR-1821](ADR-1821-a-dane-trust-anchor-record-matches-only-through-issuers-allowed-to-vouch-for-the-server.md)

## Context

A TLSA record of usage 2 names a certificate authority, not the server. RFC 7671 section 5.2 therefore has the client check that the server's
certificate names the server. Curl left that to its normal certificate check, which `-k` turns off, and `-k` is how a private anchor
is used (ADR-1128). Any certificate below the anchor was accepted for any host the record covers.

## Decision

- A usage 0 or 2 record matches only when the server's certificate names the server connected to, with or without `-k`. Otherwise the
  connection is refused with exit 60, unless another record matches.
- The names are compared as RFC 6125 says: DNS names first, the common name only when there is no DNS name, and a wildcard only as the
  whole leftmost label. A name or certificate that does not read is a mismatch. The BCL's `X509Certificate2.MatchesHostname` does it.
- The name is the host in the URL. Curl looks the records up under that name, also when its TLSA record is an alias to another
  (RFC 7671 section 7), so no other name is accepted. The further names of RFC 7672 are for mail exchangers.
- Usages 1 and 3 do not need it: they name the server's own certificate or key. RFC 7671 section 5.1 says so for usage 3. Usage 1
  relies on the normal check, which `-k` turns off on request, and its record still pins that one certificate.

## Consequences

- A private CA's certificate must name the host, as it must without `-k`.
