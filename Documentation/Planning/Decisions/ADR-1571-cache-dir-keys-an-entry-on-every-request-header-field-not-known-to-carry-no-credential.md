# ADR-1571: --cache-dir keys an entry on every request header field not known to carry no credential (BL-6584)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

Fitness finding EXT-179: `curl --cache-dir cdk -H "X-Api-Key: alicekey" https://host/a1` stored the response, and a later `curl --cache-dir cdk -H "X-Api-Key: WRONG" https://host/a1` was answered from that entry with exit 0; the origin, which would have refused the wrong key, never saw it. The same held for `Ocp-Apim-Subscription-Key`. ADR-1541 keys an entry on the request's credentials, but its list (`-u`, the URL's user information, `Authorization`, `--oauth2-bearer`, `--aws-sigv4`) leaves out the API-key header fields that many HTTP APIs authenticate with. Their names are not standard: `X-Api-Key`, `Api-Key`, `Ocp-Apim-Subscription-Key`, `X-Auth-Token`, `X-Goog-Api-Key`, `PRIVATE-TOKEN` and countless others.

## Decision

Every request header field (`-H`, and the fields earlier extension hooks add) joins ADR-1541's credential material, except a short list of fields known to carry no credential: `Accept`, `Accept-Charset`, `Accept-Encoding`, `Accept-Language`, `Cache-Control`, `Pragma`, `Connection`, `Keep-Alive`, `TE`, `User-Agent` and `Referer`. `Authorization` keeps its own `authorization=` line, so an entry stored with it keeps its key. `CacheableRequest.CredentialMaterialOf` adds a `header.<name>=<value>` line for each keyed field, the name lower-cased and the value trimmed, the lines sorted so the order of the `-H` options does not change the key. `CacheKey` hashes the lines with the rest, so no header value reaches the directory. A request whose header fields are all on the list, or that has none, has the key it always had.

A deny list, not an allow list of credential names: a credential field the list does not know is keyed, so the failure it can cause is a cache miss, never another key's response. A field that changes on every request (a request ID) makes every request miss, which costs a fetch and nothing else.

A `Cookie` field given with `-H` is keyed with the rest: the user chose it for this request, and a session cookie authenticates as a key does. ADR-1541's exclusion of cookies stays for the cookie engine (`-b`, `-c`), whose cookies change with the responses and are not part of the request's header fields when this hook keys it.

Not chosen: an allow list of known API-key field names, which misses every name it does not list; and stating the limit in ADR-1541 and the help text, which leaves the finding's weakness in place.
