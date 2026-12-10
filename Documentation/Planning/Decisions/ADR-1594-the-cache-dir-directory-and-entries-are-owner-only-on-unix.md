# ADR-1594 — The --cache-dir directory and its entries are owner-only on Unix

- Status: Accepted
- Date: 2026-12-10
- Task: BL-6665
- Amends: ADR-1541 (responses to authenticated requests are cached, keyed on their credentials)
- Decided by Claude under Stewart's delegation.

## Context

The outside fitness review (EXT-193) ran `--cache-dir cdk2` on Linux with umask 022 against responses to `-u` and
`--oauth2-bearer` requests. The directory was created `755` and each `.entry` file `644`, so any local user could read
cached authenticated response bodies. ADR-1541 stores those responses on purpose; the OAuth2 token cache (ADR-1034)
already creates its file `0600` because tokens are secrets.

## Decision

- Where the operating system has Unix permissions, `CacheDirectory` creates the directory with mode `0700`
  (`Directory.CreateDirectory(path, UnixFileMode)`) and each entry's temporary file with `UnixCreateMode` `0600`; the
  atomic move keeps that mode on the entry.
- The umask still applies, as for any created file; it can only take bits away.
- A directory that already exists keeps its mode: `--cache-dir` may name a folder the user made and shares on purpose.
- On Windows both are created as before and inherit the profile's access control list, which the finding notes is not
  affected.
- The choice is an internal constructor flag, as in `OAuth2TokenCacheFile`, so the Windows tests reach both Unix-only
  calls and the coverage gates hold there; a test excluded on Windows pins the `0700` and `0600` modes.
