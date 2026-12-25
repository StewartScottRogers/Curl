# ADR-1803: A DANE trust anchor record matches only a certificate that issued the server's

- Status: Accepted; amended by [ADR-1821](ADR-1821-a-dane-trust-anchor-record-matches-only-through-issuers-allowed-to-vouch-for-the-server.md): name constraints, extended key usage and critical extensions of the issuers are checked too; and by [ADR-1837](ADR-1837-a-dane-trust-anchor-record-needs-the-certificate-to-name-the-server.md): the certificate must name the server
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7158, EXT-266)
- Amends: [ADR-1128](ADR-1128-dane-tlsa-matcher-compares-records-with-the-chain-as-sent.md) (what usages 0 and 2 compare with)

## Context

ADR-1128 compared a PKIX-TA(0) or DANE-TA(2) record with every certificate the server sent after its own, on the ground that PKIX
verification had already checked the path. PKIX verification finds one path and ignores every other certificate sent. A server with
a certificate from any trusted CA could therefore append the real site's intermediates, which are public, and `--dane` accepted it.
RFC 6698 section 2.1.1 and RFC 7671 section 5.2 require the matched trust anchor to be on the server certificate's certification path.

## Decision

- Usages 0 and 2 compare only with the certificates `ServerCertificateIssuers` finds by walking up from the server's certificate
  through the sent ones, in any order. A step up needs the same name byte for byte, a signature that verifies, a CA with
  `keyCertSign` (or no key usage), room in its path length for the intermediates below it, and a validity period that holds now.
- Anything in doubt is left out: a certificate that does not parse, a signature algorithm Curl does not know, a version 1 root that
  does not say it is a CA. The connection is then refused with exit 60 unless another record matches.
- Whether one certificate signed another is `Curl.Tls`'s `CertificateIssuance.IsIssuedBy`, which reuses the OCSP check's certificate
  reader and signature rules. `X509Chain` was not used: which partial chains it builds from a non-root anchor differs by platform.

## Consequences

- An issuer that is not sent still cannot match, as before.
- Name constraints and certificate policies on the sent path are not checked here. PKIX verification checks them on the path it chose,
  which may be another one.
