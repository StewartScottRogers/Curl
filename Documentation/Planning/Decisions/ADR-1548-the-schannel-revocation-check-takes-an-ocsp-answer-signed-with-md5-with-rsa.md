# ADR-1548: The Schannel revocation check takes an OCSP answer signed with md5WithRSAEncryption

- Status: Accepted
- Date: 2026-12-05
- Decided by Claude under Stewart's delegation (BL-6443).

## Context

Fitness finding STD-309: a leaf under an intermediate `intOC3` names, in its AIA, an OCSP
responder whose "good" answer `openssl ocsp -rmd md5` signed with `md5WithRSAEncryption`
(1.2.840.113549.1.1.4). With `--cacert intOC3.pem`, Windows' own curl 8.23.0 (Schannel) fetches
the page and exits 0: CryptoAPI verifies the MD5 signature and takes the answer. Curl knew no
MD5 rule in `OcspSignatureAlgorithm`, so the answer did not verify, the status was unknown and
Curl exited 60 `schannel: the revocation status is unknown`. The finding allows either matching
or recording a decision to keep refusing.

The security cost of trusting an MD5 signature: MD5 has practical chosen-prefix collisions, so an
attacker who gets a responder to sign content whose prefix he can predict could pair it with a
forged answer of the same digest, and so pass a revoked certificate as good. Second preimages,
which a forgery of an answer the attacker does not shape would need, remain out of reach. An
OCSP answer's signed bytes are the responder's (its name, `producedAt`, the `CertID` and the
times); curl sends no nonce, so the client offers no attacker-chosen field.

## Decision

- Match the platform's curl. `OcspStapleVerifier.VerifyForSchannelRevocationCheck` takes an OCSP
  answer whose own signature is `md5WithRSAEncryption` and verifies, through
  `OcspSignatureAlgorithm.FindRule(..., takesMd5WithRsa: true)`. A wrong MD5 signature still
  does not verify.
- Only the answer's signature: a delegated responder certificate signed with MD5 is still not
  taken, since the finding measured only the answer, and CryptoAPI refuses MD5-signed
  certificates in a server chain.
- `OcspStapleVerifier.Verify` (`--cert-status`, OpenSSL's rules) keeps refusing MD5 as before.

Why match rather than refuse: a script that runs on Windows' curl today, against a responder
that still signs with MD5, must not start failing when it runs Curl, which is the drop-in rule.
The trust decision is the one Windows itself makes for every program that asks CryptoAPI for
revocation, so Curl adds no exposure a System32 curl user does not already carry, and a refusal
would be a stricter policy no setting turns off. A responder that signs with MD5 is the
misconfiguration; the forgery it permits needs that responder to sign attacker-shaped content.

## Consequences

The rule holds on every platform for the Schannel entry point, which only the Windows build
calls. `FitnessStd309Tests` pins both paths. Should CryptoAPI stop taking MD5-signed answers, this
rule follows it.
