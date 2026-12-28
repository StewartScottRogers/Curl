# ADR-2002 — The `--cache-dir` hook is the last transfer hook, and its key holds how the request is sent

- **Status:** Accepted
- **Date:** 2026-12-27

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-7464, BL-7471 and BL-7472.
It refines ADR-1069 and ADR-1541.

## Context

The fitness review of 2026-12-27T1135 found that a cache hit skipped every hook listed after `--cache-dir`
(`--checksum`, `--sigstore-bundle`, `--content-digest`, `--har`, `--record`), that `-L` wrote an empty file for a
cached redirect, and that one server's or request target's answer was served for another's.

## Decision

**Order.** `--cache-dir` is the last entry of `ExtensionTransferHookCatalogue`: it stands in for curl's handler, so
every other hook sees a hit's bytes exactly as it sees a download's. This settles the order for every hook at once:
checksum, sigstore, content-digest, HAR, record and replay, segments, DPoP, OAuth 2.0 and the rest are all outside
the cache. A new hook goes above the cache's line; a composition test fails when the cache is not last.
`--replay` answers before the cache is asked, and `--segments` sends `Range` requests, which are not cached.

**Segments, record and replay** (BL-7467). `--segments` sits after `--record`/`--replay` and before PrivacyPass and
DPoP. Every hook that reads a response, record included, sees the joined download as one `200` response with the
complete `Content-Length`; the hooks that authorise one request still see each segment. When a digest was asked
for and the parts carry only `Content-Digest`, the resource is fetched whole so it can be verified. A recording
that holds part of a response (a `206` for a request with no range, a body unlike its `Content-Length`) fails the
replay with exit 18. A recording keeps the body as sent, and a replay under `--compressed` decodes it with the
HTTP handler's decoder, lent to the hook by the host (BL-7486).

**Not cached.** A transfer with a content-coded body tap (`--content-digest` with `--compressed`): the cache holds
decoded bytes, so a hit could not be verified. Nor is a transfer with credentials under `--negotiate` or `--ntlm`
(`--anyauth` included): with `-u :` the login is the operating system's ticket, which no key can name.

**Redirects.** Under `-L` a response with a status of 300 to 399 and a `Location` is neither stored (its body is
discarded) nor written from the cache: the redirect is asked for again and followed. The next hop may be a hit.

**Key.** Besides ADR-1541's credentials and trust settings, the key holds what decides which server answers and what
it is asked:

- `--request-target`, and the path sent when it differs from the URI's (`--path-as-is`);
- the proxy, its user and password, `--proxy-header` and `--preproxy`;
- `--resolve`, `--connect-to`, `--unix-socket`, `--abstract-unix-socket`, `--npipe`, `--doh-url`,
  `--dns-servers` and `--haproxy-clientip`.

Client certificates were already keyed. A `DPoP` proof is new for every request, so it is left out of the key; the
access token and the key file are keyed. When in doubt a request is keyed apart, which costs a request and serves
nothing wrong. `-4`, `-6` and `--interface` are not keyed: they choose a path to the same named server.

**Sharing the directory.** An entry that cannot be read is a miss and one that cannot be written is not written;
neither fails the transfer, and no temporary file is left.

## Consequences

`--cache-dir` with `--segments` no longer stores the joined download, and `--oauth2-*`, `--privacy-pass` and
`--user-from-keychain` requests are keyed on the credential they send as well as on the options. The one request
the cache itself repeats, after a 304 that does not select its entry, reuses the first request's headers, a DPoP
proof included.
