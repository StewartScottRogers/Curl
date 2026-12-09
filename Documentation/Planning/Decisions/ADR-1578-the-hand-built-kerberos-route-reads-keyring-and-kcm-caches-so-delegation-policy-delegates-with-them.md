# ADR-1578 — The hand-built Kerberos route reads `KEYRING:` and `KCM:` caches, so `--delegation policy` delegates with them

- **Status:** Accepted
- **Date:** 2026-12-09
- **Amends:** ADR-1554 (its amendment's last paragraph)

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6550 (fitness finding STD-364).

## Context

ADR-1554 sends an off-Windows `--delegation policy` request to the hand-built Kerberos route first,
because `NegotiateAuthentication` cannot ask `GSS_C_DELEG_POLICY_FLAG`, and hands it to the system
GSS-API route, undelegated, only when the hand-built route finds no credentials. Its amendment said
the hand-built route reads `FILE:`, `DIR:` and `KCM:` caches. In the shipped binary it read only
`FILE:` and `DIR:`: `CredentialCacheStore` understood `KCM:` but the engine gave it no KCM
connector, it had no `KEYRING:` reader at all, and it ignored `krb5.conf`'s `default_ccache_name`.
So with `KRB5CCNAME=KEYRING:session:r2k` (STD-364), or a distribution that sets
`default_ccache_name = KEYRING:persistent:%{uid}` or `KCM:`, `--delegation policy` silently sent an
undelegated token where MIT GSS-API curl delegates an ok-as-delegate ticket.

## Decision

- `Curl.Kerberos` reads a `KEYRING:` cache as MIT's `cc_keyring.c` lays it out
  (`KeyringCredentialCacheReader`): the residual's anchor (`process`, `thread`, `session`, `user`,
  `persistent`, or `legacy` when absent), the collection keyring `_krb_<collection>` (`_krb` in the
  persistent keyring), the cache its `krb_ccache:primary` key names or else the collection's own
  name (`tkt` when empty), the `__krb5_princ__` and `__krb5_time_offsets__` keys, and one key per
  credential in the version 4 `FILE:` marshalling. Under `legacy` it also finds a cache an older MIT
  left in the session keyring. The kernel is reached through the injected `IKerberosKeyring`.
- `Curl.Engine` implements it as `LinuxKerberosKeyring` over libc's `syscall` with the
  architecture's `keyctl` number (libkeyutils is not always installed); off Linux it finds nothing.
  It gives the store a Unix-socket KCM connector (`UnixSocketKerberosKcmConnector`) and the
  `krb5.conf` it reads, so `default_ccache_name` and `kcm_socket` count as in MIT.
- Nothing is stored in a `KEYRING:` cache: a service ticket the hand-built route gets from the KDC
  is used unstored, as a failed `krb5_cc_store_cred` is ignored. A `KEYRING:` name stays
  `UnsupportedType` for storing.

## Consequences

- `--delegation policy` delegates for an ok-as-delegate service ticket with `FILE:`, `DIR:`, `KCM:`
  and `KEYRING:` caches alike; the undelegated system-route fallback of ADR-1554's amendment is left
  for cache types only the system library reads (`API:`, `MEMORY:`).
- The `keyctl` adapter and the KCM socket connector are thin adapters left out of the coverage
  measure (ADR-0083); the keyring layout logic is covered through an in-memory keyring
  (`KeyringCredentialCacheReaderTests`, `FitnessStd364Tests`).
- Not verified against a real kernel keyring and KDC in this change: the lane runs on Windows.

## Alternatives considered

- **In the fallback, read the ticket's ok-as-delegate flag and ask the system route for full
  delegation.** Rejected: the hand-built route cannot read the ticket without reading the cache,
  which is this decision anyway, and full delegation on the system route would delegate tickets
  without ok-as-delegate when the cache read fails.
- **Depend on libkeyutils.** Rejected: it is not installed everywhere; the `keyctl` system call is.
