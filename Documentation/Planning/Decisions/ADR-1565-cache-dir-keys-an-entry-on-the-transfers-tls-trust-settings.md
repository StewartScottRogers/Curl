# ADR-1565: --cache-dir keys an entry on the transfer's TLS trust settings (BL-6583)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

Fitness finding EXT-178: `curl --cache-dir cdk -k https://host/x` stored the response it fetched with certificate checking off, and a later `curl --cache-dir cdk https://host/x`, which verifies the server, was answered from that entry with exit 0 and never contacted the server; without the cache it fails with exit 60. One `-k` run, for example through an attacker's proxy, poisoned the cache for every verified run until the entry went stale. ADR-1541 keys an entry on how a request authenticates itself, but not on how far it trusts the server that answered.

## Decision

The TLS trust settings join the key material of ADR-1541. `ExtensionTlsTrust`, which the host already gave the extensions for `-k`, `--cacert`, `--capath` and `--ssl-no-revoke`, now also carries `--pinnedpubkey`, `--proxy-insecure`, `--proxy-cacert`, `--proxy-capath` and `--proxy-pinnedpubkey`. `TlsTrustIdentity` makes a labelled line (`tls.insecure`, `tls.cacert=<file>` and so on) of each setting that differs from the default, and `HttpCacheExtension` adds those lines to the option group's credential material, so `CacheKey` hashes them with the rest. A response fetched under one set of trust settings is reused only by a request under the same set: a `-k` repeat still hits its own entry, a verified request misses it, reaches the server and fails as it does without the cache. A request with every setting at its default has the key it always had, so existing entries stay usable.

Files (`--cacert`, `--capath`, the proxy's, a pinned key file) are keyed on their names, not their contents: unlike a client certificate (ADR-1541's amendment), a changed CA bundle does not make the stored answer belong to someone else, and a verified fetch made against it was verified when it was stored.

Not chosen: never storing or serving a response fetched with `-k`. The finding's acceptance check asks that a repeat of the `-k` request still hit the cache, and a script that talks to a test server with a self-signed certificate keeps the cache's benefit this way. Keying also separates the other trust settings (a stricter pin, another CA), which a store-or-not rule for `-k` alone would not.
