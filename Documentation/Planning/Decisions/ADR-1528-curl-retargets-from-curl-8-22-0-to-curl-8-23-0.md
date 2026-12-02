# ADR-1528 — Curl and the gap office retarget from curl 8.22.0 to curl 8.23.0

- **Status:** Accepted
- **Date:** 2026-12-02
- **Amends:** ADR-0479 (the targeted version it moved to `8.22.0`), ADR-0433 decision 6

Stewart asked for the move on 2026-12-02 ("move target to 8.23.0"). How to move, and what
becomes of SMB, were decided by Claude under Stewart's delegation (root `CLAUDE.md`,
"Decisions"). This is the retarget ADR that ADR-0433 decision 6 requires before the
targeted version moves. It follows ADR-0479's order.

## Context

All figures below were measured on 2026-12-02.

### Where Curl stands against 8.22.0

The last gap run, `Gap/Scorecards/2026-11-15_1929.md`, scores 100.0% on Windows, Linux and
macOS in all seven areas (Windows 2499 of 2499), and no `Gap/Findings` file is open. The
open work on the board against 8.22.0 is only the Deferred tasks that Stewart's decisions
keep (ADR-0871, ADR-0929, ADR-1282, ADR-1275, ADR-1279).

### curl 8.23.0

curl 8.23.0 was released on 2026-10-14 (`gh release list -R curl/curl`: tag `curl-8_23_0`).
The weekly `gap-release-watch.yml` never recorded it. Every run since 2026-10-26 failed with
"No protocols inventory was built for 8.23.0", because `Compare-UpstreamReleases.ps1` still
passed `-RepositoryRoot` to the tools that BL-1841 had changed to read `-InventoryDirectory`.
That was fixed on the `gap` branch on 2026-12-02 (`8b84f07d79`).

`RELEASE-NOTES` at `curl-8_23_0` lists four changes besides the bug fixes:

- `SMB: drop support`. The `docs/DEPRECATE.md` file says "SMB support (removed in 8.23.0)", after it
  became opt-in in 8.20.0.
- `tool_cb_wrt: inject the no-clobber number before the extension`.
- `tool_cb_wrt: try up to .9999 when no-clobbering`.
- `lib: CURL_GLOBAL_WIN32 -> CURL_GLOBAL_WINSOCK`.

The release diff from 8.22.0, built locally with the fixed tool, shows `protocols` removed
2 (`smb`, `smbs`) and `behaviour` added 67, removed 1, changed 418. Options, features,
write-out, exit codes and environment are unchanged.

### The reference build has already moved

This machine's Windows reference curl reports
`curl 8.23.0 (Windows) libcurl/8.23.0 Schannel zlib/1.3.2 WinIDN WinLDAP`, Release-Date
2026-10-14. Its protocols are `dict file ftp ftps gopher gophers http https imap imaps ipfs
ipns ldap ldaps mqtt mqtts pop3 pop3s smtp smtps telnet tftp ws wss`. The reference answers
are:

- `curl smb://127.0.0.1:1/share/x`: `curl: (1) Protocol "smb" not supported`, exit 1.
- `--proto =smb`: `curl: unrecognized protocol 'smb'` and then the `--proto` usage lines,
  exit 2.

While the target stays at 8.22.0, every Windows reference probe compares against a
different release, which is the mismatch ADR-0479 decision 1 was written to avoid.

## Decision

Curl and the gap office retarget to curl 8.23.0 now.

1. **Why.** Curl is complete against 8.22.0, and the platform's reference curl is already
   8.23.0. Staying behind leaves the gap office measuring against documents only, and it
   leaves Curl offering a protocol that the curl it replaces no longer has.
2. **SMB becomes an extended protocol (ADR-0999).** `smb` and `smbs` leave curl's protocol
   set: `-V`, `--proto`, the engine's original handlers and libcurl's protocol list. With
   `CURL_EXTENSIONS=0`, Curl answers exactly as 8.23.0 does (exit 1, exit 2). The working
   handler is not thrown away. It moves to `Curl.Extended.Protocol.Smb.UnitLibrary`, registered by
   one line in `ExtensionCatalogue.cs` after curl's handlers, so scripts that use `smb://`
   keep working. This is the case extensions exist for: a scheme the curl being replaced
   refuses. It is tested against its specification (MS-SMB2), not against curl.
3. **Order of the move.**
   1. Curl reports itself as curl 8.23.0 everywhere ADR-0479's BL-2127 listed. That covers
      `-V`, now without `smb smbs`, the User-Agent, write-out, DICT, `--ai-help`,
      `CurlVersionInfo` (`0x081700`) and `UpstreamCaseRunner.CurlVersion`, all in one
      commit. SMB leaves curl's protocol set in a separate task.
   2. The upstream test data is re-vendored at `curl-8_23_0`.
   3. The no-clobber naming and the `CURL_GLOBAL_WINSOCK` rename follow, as their own tasks.
   4. `Gap/Baselines/target.json` becomes `8.23.0`. The release watch's `scope: newest`
      findings turn into `scope: target` findings, a gap run measures all three platforms,
      and `Close GF-####` tasks are filed. This step is interactive only, because it
      writes `Gap/`.
4. **Measurements recorded on 8.22.0 stay** (as in ADR-0479 decision 4). A comment, test or ADR
   that says "as curl 8.22.0 does" stays true of what was measured. It is rewritten only
   when 8.23.0 is shown to answer differently.
5. **Linux and macOS** keep the tarball-built OpenSSL references of ADR-0505.
   `gap-platforms.yml` builds whatever `target.json` names, so they move with step 3.4.

## Follow-up tasks

- BL-6188: Curl reports itself as curl 8.23.0 in -V, the User-Agent, write-out, DICT, libcurl
  and --ai-help.
- BL-6189: smb and smbs leave curl's protocol set, as curl 8.23.0 dropped SMB (after BL-6188).
- BL-6190: SMB becomes the extended protocol `Curl.Extended.Protocol.Smb` (after BL-6189).
- BL-6191: Re-vendor the upstream test data at curl-8_23_0 (after BL-6188 and BL-6189).
- BL-6192: --no-clobber puts the number before the extension and tries up to .9999.
- BL-6193: libcurl renames CURL_GLOBAL_WIN32 to CURL_GLOBAL_WINSOCK.
- BL-6194: Move the gap office's target to curl 8.23.0 and file the tasks of the 8.23.0
  findings (interactive only; after the other six).

## Consequences

- The behaviour score is expected to drop at the first 8.23.0 run, because 67 added cases are
  measured for the first time and 418 changed ones against new text. That is the gap becoming
  visible, not a regression.
- Until `target.json` moves, the gap office still targets 8.22.0. The order above keeps
  that window short.
- `smb://` keeps working by default, through the extension. Only `CURL_EXTENSIONS=0` gives
  8.23.0's exit 1.
- When curl 8.24.0 is released, the release watch, now working, files its diff, and the same
  weighing is done in its own ADR.
