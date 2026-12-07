# ADR-1559: The Schannel build takes a good staple from a responder that chains to a trust anchor, and a good staple overrules the leaf's own CRL

- Status: Accepted
- Date: 2026-12-07
- Decided by Claude under Stewart's delegation (BL-6496)

## Context

Fitness finding STD-341 found two cases where Curl's Windows build refused a server that curl
8.23.0's Schannel build accepts. Both use `--cacert` and a stapled OCSP response:

1. The leaf is under intermediate `intOK`, and its CRL distribution point is dead. The server
   staples "good", signed by a responder that the **root** issued, not intOK. The responder has
   `id-kp-OCSPSigning` and `id-pkix-ocsp-nocheck`, and the response carries it.
2. The leaf is under intermediate `intRev`, and intRev's reachable CRL lists it as revoked. The
   server staples "good", signed by intRev.

Both were measured on 2026-12-07 with `C:\Windows\System32\curl.exe` 8.23.0. The PKI was built
with openssl, served with `openssl s_server -status_file`, and the CRLs were served by a
PowerShell listener. Real curl exits 0 in both cases: directly, through `-x https://` with
`--proxy-cacert`, and for case 2 with `--ssl-revoke-best-effort` too. With no staple, real curl
exits 60: "the revocation status is unknown" for case 1 and "... has been revoked" for case 2.
Curl exited 60 in every form.

More responders, each stapling "good" for case 1's leaf, showed where CryptoAPI draws the line:

| Responder | `--cacert root.pem` | `--cacert intok.pem` |
| --- | --- | --- |
| issued by root, OCSP signing, nocheck | 0 | - |
| issued by root, OCSP signing, no nocheck, no CDP | 0 | - |
| issued by root, OCSP signing, no nocheck, reachable empty CRL | 0 | - |
| issued by root, OCSP signing, no nocheck, dead CDP | 0 | 60 unknown |
| issued by root, OCSP signing, nocheck, dead CDP | 0 | 60 unknown |
| issued by root, no OCSP signing usage | 60 unknown | - |
| issued by an untrusted self-signed root | 60 unknown | - |
| issued by a second root in the `--cacert` bundle | 0 (bundle) | - |
| issued by sibling intermediate intRev, intRev not carried | 60 unknown | 60 unknown |
| issued by intRev, intRev carried in the response | 0 | 60 unknown |
| issued by intOK, OCSP signing, nocheck | 0 | 0 |
| issued by intOK, no nocheck, dead CDP (ADR-1488) | 60 unknown | 60 unknown |

## Decision

- `OcspStapleVerifier.VerifyForSchannelRevocationCheck` takes an optional chain builder. Some
  responders are not named as issued by the issuer of the certificate asked about. Such a
  responder is authorised when it names `id-kp-OCSPSigning`, has not expired, and the chain
  builder takes it to a trust anchor through the certificates the response carries. Its CRL
  distribution points do not count, as the table shows. A responder the issuer issued stays
  under ADR-1488's `id-pkix-ocsp-nocheck` rule.
- The chain builder is supplied by `ServerCertificateVerification` for a stapled response. It
  builds an `X509Chain` for the responder with the server chain's own trust mode and anchors (the
  `--cacert` or `--proxy-cacert` file, or the system store), the OCSP signing application policy,
  the response's certificates as the extra store, and no revocation check.
- A good staple from the leaf's issuer now also clears a chain whose only faults are revocation
  statuses, a revoked one included. This holds only while no intermediate below the anchor is
  revoked or has an unknown status, because the staple answers for the server's own certificate
  alone. CryptoAPI reads the staple Schannel attached before any CRL.
- `OcspStapleVerifier.Verify` follows curl's OpenSSL build (`--cert-status`) and is unchanged. So
  is the OCSP check below a non-self-signed anchor, which passes no chain builder.

## Consequences

- Both STD-341 cases exit 0, as they do with curl 8.23.0, and every row of the table above
  matches. BL-6478's forged look-alike staple (STD-325) still exits 60: a look-alike responder
  chains to no anchor.
- The rule is measured only with `--cacert` and `--proxy-cacert`. Without them it applies the
  same way against the system store, but that is not measured.
