# ADR-1867: over QUIC on Windows --ca-native trusts the given roots beside the Windows stores

- **Status:** Accepted
- **Date:** 2026-12-23
- **Amends:** ADR-1796
- **Amended by:** ADR-1896 (`CURL_CA_BUNDLE`, `SSL_CERT_FILE` and `SSL_CERT_DIR`)

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7146.

## Context

With `--ca-native` Curl used only one source over HTTP/3: `--cacert` replaced the Windows stores, and `--capath` was left out.

Measured on 2026-12-23 on Windows with curl 8.24.0 and `--http3-only`, against a public server the Windows stores trust and two private roots, A and C:

| Options | Public | Root A | Root C |
|---|---|---|---|
| `--ca-native` | 0 | 60 | 60 |
| `--ca-native --cacert C` | 0 | 60 | 0 |
| `--ca-native --capath <C>` | 0 | 60 | 0 |
| `--ca-native --cacert A --capath <C>` | 0 | 0 | 0 |
| `--ca-native --cacert <unusable>` | 0 | 60 | 60 |
| `--ca-native --cacert <unusable> --capath <C>` | 0 | 60 | 60 |
| `--ca-native --cacert C --crlfile <C's list>` | 60 | 60 | 0 |

`-v` names the Windows stores, the file and the directory. An unusable file, one with an unreadable certificate after a good one included, adds
`error setting certificate verify locations, continuing anyway` before `CAfile:`; without `--ca-native` it is exit 77.

## Decision

- On the Windows build `QuicDialer` trusts the roots of `--cacert` and `--capath` beside the Windows stores when `--ca-native` is given, and judges the
  certificate as the OpenSSL build does, `--crlfile` included.
- A chain that only the Windows stores trust keeps the online revocation check, with `--ssl-no-revoke` and `--ssl-revoke-best-effort`. Whether curl
  checks there was not measured, so the stricter behaviour of ADR-1781 stays. A chain to a root given is not checked, as with `--cacert` alone.
- An unusable `--cacert` file is passed over, and the `--capath` directory with it.
- An intermediate the server did not send may come from the Windows CA store, which curl reads too. None is downloaded.
- A CA blob beside `--ca-native`, `-k` and the OpenSSL build behave as before.

## Consequences

- A revoked certificate only the Windows stores trust is exit 60 with `--cacert` or `--capath` given, where it is 35 with `--ca-native` alone.
- curl applies `--crlfile` to the Windows stores without `--cacert`. Curl does not (BL-7270).
