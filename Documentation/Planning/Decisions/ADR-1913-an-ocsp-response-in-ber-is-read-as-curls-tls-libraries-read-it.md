# ADR-1913: an OCSP response in BER is read as curl's TLS libraries read it

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1894

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7317.

## Context

Curl took an OCSP response that is BER but not DER for a malformed one. Measured on 2026-12-24 with 96 stapled responses, good and revoked,
against a test server on the same computer. `--cert-status` is curl 8.24.0 on Linux over TCP (OpenSSL 3.5.10 and 4.1.1) and HTTP/3
(OpenSSL 4.1.1), and on Windows over both (LibreSSL). Schannel is the stapled revocation check of the curl 8.23.0 Windows carries. "Taken"
means a good response is good and a revoked one revoked; "refused" is exit 91 or, for Schannel, exit 60 with the status unknown.

| What is not DER | `--cert-status` | Schannel |
|---|---|---|
| a four-byte length outside the signed data: of the response, any value around the `BasicOCSPResponse`, itself, the signature's algorithm or the signature | taken | taken |
| an indefinite length of the same sequences | taken | taken, but refused for the signature's algorithm |
| the `response` octet string, sent in parts | taken | refused |
| the signature, sent in parts | refused | refused |
| a length in the signed data, the signature over the DER form | taken | refused |
| a length in the signed data, the signature over the bytes as sent | refused | taken |
| the length of the responder's name, the signature over the DER form | refused | refused |
| the same, the signature over the bytes as sent | taken | refused |
| an octet string in the signed data, sent in parts | OpenSSL: taken over the DER form; LibreSSL: refused | refused |

OpenSSL and LibreSSL keep the values they read, not the bytes, and write the signed data again as DER to check the signature. Only a name
keeps its own encoding.

## Decision

- `OcspBasicResponse.Read` reads BER and is told which check it reads for.
- `BerLengthNormalisation` writes the signed data again with DER lengths, and the fields are read from that under DER's rules. For
  `--cert-status` the signature is checked over that form, for the Schannel build over the bytes as sent.
- The rest follows the table, but for two rows where Curl refuses what curl on OpenSSL takes: a responder name that is not DER, and a string
  in parts inside the signed data. LibreSSL refuses the second too. Nothing is known to write either, and refusing is the safe side.

## Consequences

- What is judged is always what was signed: the DER form holds the same values as the bytes sent.
- A revoked response in BER is reported as revoked. The Schannel build's check took it for no answer before.
- Values nested more than 30 deep are refused, so a hostile response cannot exhaust the stack.
