# ADR-0817: The OpenSSL build expands `--ciphers` as an OpenSSL cipher string

- Status: Accepted
- Date: 2026-10-26
- Task: BL-3552
- Decided by Claude under Stewart's delegation.
- Amends ADR-0011's reading of `--ciphers` in the OpenSSL build.

## Context

ADR-0011 matched each `--ciphers` entry against suite names only, so `DEFAULT`, `HIGH:!aNULL`,
`aRSA` and `DEFAULT@SECLEVEL=0` selected nothing and Curl failed with exit 59 where curl's OpenSSL
build (8.18.0, OpenSSL 3.5.5, measured in WSL against `openssl s_server -tls1_2`) prints
`hello tls` and exits 0 (third-party gap report CGR-023). curl hands the value to OpenSSL's
`SSL_CTX_set_cipher_list`, so the expansion is OpenSSL's, not curl's.

## Decision

`OpenSslCipherString` expands `--ciphers` with `SSL_CTX_set_cipher_list`'s rules
(`ssl_cipher_process_rulestr`), over the TLS 1.2-and-below suites of `OpenSslCipherSuites`' table:

- The table is in the order of OpenSSL 3.5.5's `ALL` list (`openssl ciphers -s -tls1_2 ALL`);
  every alias selects its suites in that order. `DEFAULT` at the start of the value is OpenSSL's
  default list, the table without the DHE-DSS suites (`COMPLEMENTOFDEFAULT`), which is the list
  offered when `--ciphers` is absent.
- Elements are separated by `:`, `,`, `;` and spaces. A plain element adds the suites not yet
  in the list and not killed, `-` removes them, `!` removes them for good, `+` moves them to the
  end; aliases joined by `+` select their intersection. The aliases are the key exchange,
  authentication, cipher, MAC, protocol and strength names OpenSSL defines that select any suite
  of the table (`ALL`, `HIGH`, `aRSA`, `kECDHE`, `ECDHE`, `AESGCM`, `SHA1`, `TLSv1.2` and so on)
  and every OpenSSL suite name; an unknown alias selects nothing and is skipped, as OpenSSL skips it.
- `@STRENGTH` sorts the list by cipher strength, keeping the order of equals; `@SECLEVEL=0` to `5`
  removes no suite from the list (the amendment below says what each level lets be offered); the server's certificates are
  held to the level (ADR-1684). Any other `@`
  command, or an empty alias (`!!`), is OpenSSL's `invalid command` and fails the value: exit 59.
- An element starting `TLS_` that names a suite stays that suite, as ADR-0011 has it.
- `DHE-DSS-DES-CBC3-SHA` stays selectable by name only: OpenSSL 3.5.5 has 3DES disabled, so no
  alias selects it.

A list left empty is exit 59 with `failed setting cipher list: <value>`, as before.

## Consequences

The repro commands of CGR-023 succeed; `--tls13-ciphers` is unchanged (OpenSSL reads it as a
plain list). The suites OpenSSL has and `TlsCipherSuite` lacks (CCM, the ECDHE ARIA and CAMELLIA
suites) are not offered, as before.

## Amendment (BL-7420, 2026-12-27)

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 and OpenSSL 3.5.10
(`curlimages/curl:8.24.0`) against `openssl s_server` 3.5.9, each name of
`openssl ciphers -v ALL:COMPLEMENTOFALL:@SECLEVEL=0` on its own.

- Every TLS 1.2 suite name of that list is taken by `--ciphers`: the CCM, ARIA, Camellia, anonymous and
  NULL ones the table lacked, and the PSK and SRP ones. This replaces the last sentence above.
- The added names are selected by the aliases too, as the amendment below says; `DEFAULT` does not hold them.
- Curl's TLS has no PSK or SRP key exchange, so those suites are never offered. A list that leaves
  nothing to offer is exit 35 `no ciphers available`, which is what curl, with no PSK or SRP set up,
  gives for them; it was exit 59. Beside a suite that can be offered, or a TLS 1.3 one, they change nothing.
- Anonymous, NULL and CCM_8 suites, `TLS_AES_128_CCM_8_SHA256` included, are offered only at
  `@SECLEVEL=0`, as measured. The TLS 1.3 CCM_8 suite was refused at every level before.

## Amendment (BL-7455 and BL-7230, 2026-12-27)

Decided by Claude under Stewart's delegation. Measured with curl 8.24.0 and OpenSSL 3.5.10 by the
ClientHello it sends to `openssl s_server`, each alias as `ALIAS:@SECLEVEL=0` and as `ALIAS`.

- The table is one list in OpenSSL 3.5.10's order, with the PSK and SRP suites after it, and each alias
  selects from it what curl offered: `ALL`, `HIGH`, `MEDIUM`, `aRSA`, `kRSA`, `CBC`, `MD5`, `AESCCM`
  and the rest. `SSLv3` and `TLSv1` are different sets: `TLSv1` is the SHA-1 and NULL-SHA ECDHE suites,
  `SSLv3` the other SHA-1 and MD5 ones.
- `DEFAULT`, and no `--ciphers`, offer the 27 suites they did: no DSS, CCM, ARIA, Camellia, anonymous,
  NULL or export suite.
- A CCM_8 suite counts as 64 bits, so `HIGH` leaves it out, `MEDIUM` is the CCM_8 suites and `@STRENGTH`
  puts them last.
- `SUITEB128`, `SUITEB128ONLY` and `SUITEB192` select their suites only; Curl does not narrow the groups
  and signature schemes as OpenSSL's Suite B mode does.
- `--sigalgs`, or `openssl.cnf`'s list, takes out every TLS 1.2 suite whose authentication none of its
  schemes can sign for: an RSA-only list drops the ECDSA and DSS suites, an ECDSA-only one (Ed25519 and
  Ed448 included) also the static-RSA ones. Anonymous suites stay. With nothing left and no TLS 1.3 it is
  exit 35 `no ciphers available` before the ClientHello.

## Amendment (BL-7460, 2026-12-27)

Decided by Claude under Stewart's delegation. This replaces what the amendment above says of `SUITEB*`. A `--ciphers` or
`CipherString` value that starts `SUITEB128ONLY`, `SUITEB128C2`, `SUITEB128` or `SUITEB192` turns OpenSSL's Suite B mode on
and the rest of the value is ignored; the word anywhere else selects nothing. The mode's suites, groups and signature schemes
replace every other list, `--curves` and `--sigalgs` included (still read, and still refused when unusable). Key shares stay
the default ones, though the hello does not list their groups; when `--curves` or `openssl.cnf` names groups, one share is
sent, for the mode's first group. Turned on by `openssl.cnf` it stays on whatever `--ciphers` names, unless that names another
mode. Under `--tlsv1.3` curl hands OpenSSL no cipher list, so `--ciphers` turns nothing on. Measured with curl 8.24.0 on
OpenSSL 3.5.10 by its ClientHello, over TCP; HTTP/3 is unchanged. OpenSSL's Suite B checks of the server's chain are not done.
