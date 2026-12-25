# ADR-1945: Over HTTP/3 on Windows, --curves takes every curve LibreSSL names

- Status: Accepted
- Date: 2026-12-24
- Decision: Decided by Claude under Stewart's delegation (BL-7330)
- Amends: [ADR-1923](ADR-1923-over-http-3-on-windows-curves-is-read-as-libressl-reads-it.md) (its last consequence, the refused names)

## Context

curl 8.24.0's official Windows build (LibreSSL 4.4.1) was measured on 2026-12-24 with `--http3-only` and every curve name of LibreSSL's list, alone and as the third of three:

- Every curve of RFC 4492 and RFC 7027 is a known name, by its SEC name and by its NIST name if it has one, but `secp192r1`, `secp256r1` and `K-256` are not (exit 59).
- `secp224k1` (0014), `secp224r1` and `P-224` (0015), `secp256k1` (0016) and `brainpoolP256r1`, `P384r1` and `P512r1` (001a to 001c) get a key share.
- Groups 0001 to 0013 have no key share. As the first or second group they end the transfer with exit 55, `Failed sending data to the peer`; as a later group they are
  offered in `supported_groups`.

## Decision

- `LibreSslGroupList` knows every name. `TlsNamedGroup.CanLibreSslShare` and `CanLibreSslOffer` hold the two rules, and `Tls13ClientSettings.OffersGroupsAsLibreSsl` turns
  them on for the Windows QUIC hello alone; OpenSSL's TLS 1.3 still refuses these curves.
- `QuicDialer` ends a hello that needs a share LibreSSL cannot make with exit 55, before it opens a socket.
- secp224k1, secp224r1 and secp256k1 use the base class library's ECDH, as the other NIST curves do (ADR-1639); the brainpool curves keep the hand-built one.

## Consequences

- Apple's cryptography lacks the three SEC curves. Only the Windows build reads `--curves` this way, so no transfer needs them there; their tests skip macOS.
- Windows writes a secp224k1 coordinate as 29 bytes, a zero after the 28; `EcdhKeyShare` takes it off and puts it back.

## Alternatives considered

- **Run the three curves on the hand-built brainpool arithmetic.** It would work on macOS too, where nothing uses it. Rejected.
