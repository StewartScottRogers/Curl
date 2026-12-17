# ADR-1641 — Curl and the gap office retarget from curl 8.23.0 to curl 8.24.0

- **Status:** Accepted
- **Date:** 2026-12-16
- **Amends:** ADR-1528 (the targeted version it moved to `8.23.0`), ADR-0433 decision 6

Stewart approved the move on 2026-12-16. How to move, and what becomes of NTLM, were decided by
Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"). This is the retarget ADR that
ADR-0433 decision 6 requires. It follows ADR-1528's order.

## Context

All facts below were read on 2026-12-16 from the two release tarballs, whose SHA-256 values match
`Gap/Baselines/curl-8.23.0.json` and `curl-8.24.0.json`. No curl 8.24.0 binary was run for this ADR.

### Where Curl stands against 8.23.0

The last gap scores are 2977 of 2977 on Linux and on macOS, and 2927 of 2928 on Windows. `Backlog`,
`Doing` and `Blocked` are empty.

### curl 8.24.0

curl 8.24.0 was released on 2026-12-09. The release watch recorded it on the `gap` branch on
2026-12-15 (`8adfd3050c`), with findings GF-0136 to GF-0138.

`RELEASE-NOTES` lists three changes besides about 450 bug fixes:

- `NTLM: drop support`. `--ntlm` and `--proxy-ntlm` stay as options that fail as unsupported.
- `openssl: remove the common name fallback`.
- `removed local crypto implementations`. This concerns builds without a TLS library, which Curl
  does not match.

In `tests/data`, 83 cases are added, 54 removed and 2,010 changed. All but
504 of the changed ones only lose comment or blank lines. Three options' help categories change. No option or exit code is added or removed.

### The reference builds

Git for Windows ships curl 8.24.0 only in the release candidate `v2.98.0-rc2.windows.1`
(2026-12-15). Its latest stable release, 2.56.1.windows.2, predates curl 8.24.0.

## Decision

Curl and the gap office retarget to curl 8.24.0 now.

1. **Why.** Curl is complete against 8.23.0, so there is nothing to finish first, and 8.24.0 is what
   Git for Windows ships next.
2. **NTLM leaves curl's own behaviour and comes back as an extension for HTTP only.** HTTP, proxies,
   mail, LDAP, `-V` and `Libcurl` lose NTLM, and nothing picks it by itself. `--ntlm` and
   `--proxy-ntlm` then work again by default through `Curl.Extension.Ntlm`, so scripts that name them
   keep working, as `smb://` does (ADR-1528 decision 2). With `CURL_EXTENSIONS=0` Curl refuses them
   with exit 2, as 8.24.0 does. Mail and LDAP get no extension: there NTLM was one mechanism among
   several the server offers. `Curl.Ntlm` stays, for the extension and SMB.
3. **The Common Name fallback goes** where Curl matches the OpenSSL build, so on Linux and macOS a
   certificate needs a matching subjectAltName. It gets no extension, because accepting such a
   certificate would weaken verification. Windows matches the Schannel build and is unchanged.
4. **Order of the move.** `target.json` moves last. Moved first, the gap run would fail cases only
   because Curl still said 8.23.0.
   1. The version strings (BL-6741).
   2. NTLM (BL-6742, BL-6743, BL-6744), the Common Name (BL-6745) and the manual and help (BL-6746).
   3. The upstream test data at `curl-8_24_0` (BL-6747).
   4. A check of the release's bug fixes that no upstream case covers (BL-6748).
   5. `Gap/Baselines/target.json` and a gap run on all three platforms (BL-6749). This is interactive
      only, because it writes `Gap/`.
5. **Measurements recorded on 8.23.0 stay** (as in ADR-1528 decision 4). One is rewritten only when
   8.24.0 is shown to answer differently.
6. **The Windows reference** for the gap run is an 8.24.0 Schannel build: stable Git for Windows once
   it ships one, or until then a PortableGit of the release candidate through
   `CURL_GAP_REFERENCE_CURL`, as BL-6194 did with 2.56.1.2.

## Consequences

- The behaviour score is expected to drop at the first 8.24.0 run, because the added cases are
  measured for the first time. That is the gap becoming visible, not a regression.
- Until BL-6749, the gap office still targets 8.23.0, so a gap run in between reports false gaps.
- A script that relied on `--anyauth` or a mail server choosing NTLM stops authenticating, as it does
  with curl 8.24.0.
- On Linux and macOS a server whose certificate names its host only in the Common Name is refused.
