# ADR-1897: over HTTP/3 on Windows --crlfile applies to a chain the Windows stores trust

- **Status:** Accepted
- **Date:** 2026-12-24
- **Amends:** ADR-1867

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7270.

## Context

Over HTTP/3 on Windows Curl read `--crlfile` only when `--cacert` or `--capath` was given. Without them it judged by the Windows stores as
Schannel does, which ignores the option.

Measured on Windows with curl 8.24.0 (LibreSSL 4.4.1) and `--http3-only`:

| Options | Server | curl |
|---|---|---|
| `--ca-native` | public, trusted by the Windows stores | 0 |
| `--ca-native --crlfile <another CA's list>` | the same | 60 |
| `--crlfile <a list>`, with or without `--ca-native` | under a private root nothing trusts | 60 |
| `--crlfile <a file that holds no list>`, with or without `--ca-native` | any | 82 |
| the same with `-k` | any | 0 |
| `--crlfile <a missing file>`, with `-k` too | any | 2 |
| `--cacert C --crlfile <C's list>`, with or without `--ca-native` | under root C | 0 |
| the same with C's list naming the certificate, or with another CA's list | under root C | 60 |

The first two rows are from 2026-12-23, the others from 2026-12-24 against servers on the same computer.

Not measured, because no server on this computer can be under a root the Windows stores trust without changing a store: `--crlfile` without
`--ca-native`, and the CA's own list, for such a server. `-v` names the Windows stores as the trust anchors in both cases, and only those.
curl refuses the self-signed certificate those stores hold here with and without a list (BL-7323), so it shows nothing.

## Decision

- On the Windows build a QUIC connect with `--crlfile` and no CA file or directory is judged as with `--ca-native --cacert` (ADR-1867): by the
  Windows stores, as the OpenSSL build judges, with the lists applied. A chain without a list of its CA is refused with exit 60, as OpenSSL
  and LibreSSL do.
- It is the same without `--ca-native`, because curl then trusts the same stores.
- Over TCP the Schannel build still ignores the option.

## Consequences

- `--crlfile` over HTTP/3 on Windows now refuses a public server unless the file holds the lists of its CAs, as in curl.
- The online revocation check stays beside the lists, so nothing refused before is accepted. A certificate it finds revoked is exit 60 there
  and 35 without the option.
