# ADR-2022: over HTTP/3 on Windows a store root that may not sign certificates is not trusted

- **Status:** Accepted
- **Date:** 2026-12-28
- **Amends:** ADR-1867

**Decided by Claude under Stewart's delegation** (root `CLAUDE.md`, "Decisions"), for BL-7323.

## Context

The .NET development certificate is self-signed, is no CA, and stands in the Windows root store of a developer's computer. Over HTTP/3 on
Windows curl 8.24.0 (LibreSSL 4.4.1) refuses a server that sends it with exit 60, with and without `--ca-native`; Curl accepted it (ADR-1896).

Measured on 2026-12-24 on Windows with `--http3-only` against servers on the same computer, each with a self-signed certificate for `localhost`:

| The certificate | no option | `--cacert` names it, with or without `--ca-native` |
|---|---|---|
| a CA whose key usage signs certificates, or has no key usage | 60 | 0 |
| a CA without certificate signing in its key usage | 60 | 0 |
| no CA, with no key usage | 60 | 0 |
| no CA, with the development certificate's extensions | 60 | 0 |
| a CA for client authentication only | 60 | 0 |

None of these is in a Windows store, so the first column shows only that nothing trusts them. LibreSSL itself therefore does not mind a
self-signed server certificate. curl does the refusing: it copies the certificates of the Windows `ROOT` and `CA` stores into LibreSSL's store,
and its source (`ossl_win_load_store` in `lib/vtls/openssl.c`) leaves out each whose key usage is present without certificate signing. The
development certificate's holds digital signature and key encipherment only.

Measured on 2026-12-28 with the development certificate itself, already in this computer''s stores and only read: exit 60 with `%{ssl_verify_result}` 1
without an option and with `--ca-native`, exit 0 with `--cacert` naming it, with or without `--ca-native`.

Not measured, because no store may be changed for it: a self-signed certificate in a Windows store that curl does import. This
computer's stores hold none for `localhost` whose key this computer could serve. That such a one is accepted is read from the source
and from the `--cacert` column.

## Decision

- Over QUIC on the Windows build a chain the Windows stores trust is refused with exit 60 when its root has a key usage without certificate
  signing, unless `--cacert` or `--capath` leads to it. The rule is the same for a server certificate that is its own root and for a CA.
- Over TCP the Schannel build still accepts it.
- curl also leaves out a certificate whose extended key usage lacks server authentication. Windows refuses a chain under such a root already.

## Consequences

- `curl --http3-only https://localhost:<port>/` on Windows refuses a development server with the .NET development certificate, as curl does. `-k` or
  `--cacert` with that certificate reaches it.
