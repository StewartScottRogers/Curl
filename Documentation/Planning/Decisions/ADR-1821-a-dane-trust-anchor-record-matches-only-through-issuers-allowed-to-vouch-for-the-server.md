# ADR-1821: A DANE trust anchor record matches only through issuers allowed to vouch for the server

- Status: Accepted; amended by [ADR-1837](ADR-1837-a-dane-trust-anchor-record-needs-the-certificate-to-name-the-server.md): the certificate must name the server too, so the last consequence no longer holds
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7225)
- Amends: [ADR-1803](ADR-1803-a-dane-trust-anchor-record-matches-only-a-certificate-that-issued-the-servers.md) (which sent certificates a usage 0 or 2 record may match)

## Context

ADR-1803's walk up from the server's certificate did not read name constraints. Under `-k` the DANE check alone decides, so the
holder of a sub-CA limited to `other.test`, below the anchor a site publishes, could issue a certificate the site's record accepted.

## Decision

`ServerCertificateIssuers` also leaves out an issuer, and so every anchor reached only through it, when:

- its name constraints (RFC 5280 section 4.2.1.10) do not permit, or exclude, a DNS name or address of the server's certificate, or
  **the name of the server connected to**. Under `-k` nothing else compares the certificate's names with the server's, so a
  certificate for `other.test` would otherwise pass the constraint and still be used for another site;
- it has a constraint of a form other than `dNSName` and `iPAddress`, one with a `minimum` or `maximum`, or a constraint or name that
  does not read as one. An exclusion is read as widely as it can be: a leading dot excludes the domain itself too, and a wildcard
  name that would cover something excluded is excluded;
- it has an extended key usage without server authentication or `anyExtendedKeyUsage`;
- it has a critical extension other than key usage, basic constraints, name constraints and extended key usage. Critical
  certificate policies, policy mappings and policy constraints are among those refused.

Non-critical extensions Curl does not evaluate are ignored, as RFC 5280 section 4.2 says; policies are not processed.

`Curl.Networking`'s `CertificateNameConstraints` was not used: it reproduces what each platform's curl does with a chain, which
lets some forms it cannot compare pass, and this check has to refuse them.

## Consequences

- A private CA below a `directoryName`, email or URI constraint cannot be matched by a usage 0 or 2 record; publish a usage 1 or 3
  record of the server's certificate instead.
- The names of the intermediates themselves are not compared with the constraints: they never identify the server.
- Without name constraints on the path, `-k` still leaves the certificate's names unchecked against the server's.
