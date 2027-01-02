# Curl.Extension.HttpCache.UnitLibrary

The HTTP cache extension's RFC 9111 core (ADR-0999, ADR-1020). Namespace `Curl.Extension.HttpCache`.
It references only `Curl.Extension.Abstractions.UnitLibrary` and the shared layers it brings.

- `HttpCacheExtension` gives the `--cache-dir <dir>` option, its description and its hook activator, which
  `Curl.Extension.Composition` registers (ADR-1069).
- `RequestedReuse` applies the request's `no-cache`, `max-age`, `max-stale`, `min-fresh` and `Pragma: no-cache`; `only-if-cached` with nothing reusable is a 504 (ADR-1763).
- `HttpCacheTransferHook` answers a reusable stored response without the origin (§4.2) with its current age in an `Age` field (§4), revalidates one it may not reuse
  and writes it in place of a 304 that selects it (§4.3; a 304 with no validator does, ADR-1683; after one that does not, to a request with no condition of its own, the request goes again without one, ADR-1871), and stores what §3 allows; `CacheableRequest`
  decides which transfers it handles (plain GET of the whole resource) and `StoredResponseOutput` writes a
  stored response to the transfer's outputs, applying `-f`, `--fail-with-body` and `--max-filesize`; a status `--retry` retries is not stored (ADR-1740). An unsafe method (any but GET, HEAD, OPTIONS, TRACE)
  that gets a 2xx or 3xx status removes the entries for its target URI and its same-origin `Location` and
  `Content-Location` (§4.4, BL-6382).

- The hook is the catalogue's last, so every other hook sees a hit as it sees a download; under `-L` a redirect with a `Location` is neither stored nor served; an entry that cannot be read is a miss (ADR-2002).
- `RequestRouteIdentity` and `ConnectionRouteIdentity` key the request target sent, the proxy and the options choosing the server (`--resolve`, `--connect-to`, `--unix-socket`, `--npipe`, DNS), so one server's answer is not served as another's (ADR-2002).
- `ResponseStorability` decides whether a response may be stored (§3, §3.5).
- `FreshnessCalculator` computes the freshness lifetime (§4.2.1, §4.2.2), the current age (§4.2.3)
  and `CacheEntryUsability` against an injected `TimeProvider`.
- `CacheValidation` builds the conditional request header fields (§4.3.1), decides whether a 304
  selects the stored response and applies its header fields (§3.2, §4.3.4).
- `CacheKey` derives an entry's file name from the method, the target URI (§2) and a SHA-256 of the request's credentials, if any (§3.5, ADR-1541), which include every request header field `CacheableRequest` does not know to carry no credential, such as `X-Api-Key` (EXT-179, ADR-1571), and the `-b name=value` cookie strings the request sends (EXT-210, ADR-1614); a transfer whose cookie engine is on, by a `-b` cookie file or a `-c` jar (`HttpRequestOptions.MaySendStoredCookies`), is not cached at all, because the engine picks its cookies out of the hook's sight (ADR-1614, ADR-1811);
  `CacheDirectory` writes and reads one `StoredResponse` per `<key>.entry` file, encoded by
  `StoredResponseEncoding`; a corrupt or truncated file reads as no entry. Off Windows it creates the directory
  `0700` and each entry `0600` (EXT-193, ADR-1594).
- `ContentDecodingIdentity` makes `--compressed`, `--tr-encoding` and `--raw` part of the key, so a body is served only to a request that decodes it the same way (EXT-243, ADR-1741).
- `ClientCertificateIdentity` makes the TLS client certificates (`--cert`, `--key`, `--proxy-cert`) part of the credential material (EXT-163, ADR-1541).
- `TlsTrustIdentity` makes the TLS trust settings (`-k`, `--cacert`, `--capath`, `--ssl-no-revoke`, `--ssl-revoke-best-effort`, `--cert-status`, `--crlfile`, `--pinnedpubkey` and the proxy's) part of the key material, so a response fetched with `-k` is not served to a request that verifies (EXT-178, ADR-1567).
- `CertificateCheckIdentity` does the same for the other extensions' certificate checks (`--require-sct`, `--mldsa-verify`, `--dane`); a new certificate check option is added to its list (EXT-357, ADR-2060).
- `CacheControlDirectives`, `DeltaSeconds`, `HttpDate` and `HttpHeaderValues` parse the fields
  those rules read.

Tested against the specification, not against curl. Held to the four quality gates in the root
`CLAUDE.md`. Its tests are in `Curl.Extension.HttpCache.UnitTests`.
- A `--negotiate` or `--ntlm` transfer with credentials is not cached: `-u :` logs in with the operating system's
  ticket, which no key can name (ADR-2002).
