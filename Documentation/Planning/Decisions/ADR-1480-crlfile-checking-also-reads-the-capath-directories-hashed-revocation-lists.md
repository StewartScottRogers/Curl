# ADR-1480: `--crlfile` checking also reads the `--capath` directories' hashed revocation lists

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation
- Task: BL-6105 (fitness finding STD-233)
- Amends: ADR-0197

## Context

ADR-0197 made the OpenSSL build check the lists of `--crlfile` alone. curl's OpenSSL
build also has OpenSSL's hashed directory lookup (`by_dir.c`) on the `--capath` or
`SSL_CERT_DIR` directories, which supplies CRL files once CRL checking is on. The
2026-11-28 fitness review measured curl 8.18.0 on Linux refusing a chain as
`certificate revoked (23)` from a `<hash>.r0` file alone, where Curl accepted it or
refused it as `unable to get certificate CRL (3)`.

## Decision

With `--crlfile` given, the OpenSSL build looks up each certificate's lists as OpenSSL does:

- In a `--capath` directory it reads `<issuer name hash>.r0`, `.r1` and on, until a
  number is missing or a file does not load (unreadable, no `X509 CRL` block, or a block
  that does not decode; lists decoded before the bad block stay).
- The next directory is read only while no list from that issuer is held, from the
  `--crlfile` or an earlier directory.
- Among the lists from one issuer, those valid now come first, then the newest
  `thisUpdate` wins, as OpenSSL's `get_crl_sk` chooses; on a tie the `--crlfile` list,
  read first, stays. This replaces ADR-0197's "the first valid one".

Without `--crlfile` no revocation list is read, and the Schannel build reads none either way.

The OpenSSL rules above come from the review's measurements and OpenSSL's source
behaviour; the directory-order and tie rules were not measured separately, since lanes
run only the Windows Schannel curl.

## Consequences

A revoked certificate listed only in a hashed directory is refused with exit 60. An HTTPS
proxy gets the same lookup from `--proxy-capath` when its lists come from `--proxy-crlfile`.
