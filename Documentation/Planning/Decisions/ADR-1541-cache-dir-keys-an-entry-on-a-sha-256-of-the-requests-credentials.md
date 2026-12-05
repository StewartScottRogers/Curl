# ADR-1541: --cache-dir keys an entry on a SHA-256 of the request's credentials (BL-6379)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

Fitness finding EXT-147: `--cache-dir` stored a response fetched with `-u alice:pa` under a key of method and target URI only, so a request with `-u bob:WRONG`, or with no credentials, was answered with alice's response and the origin never checked them. ADR-1069 made the cache a private cache (RFC 9111 §1), but one cache directory is commonly shared by scripts running as different accounts, so it acts as a shared cache, and RFC 9111 §3.5 asks a shared cache to reuse a response to a request with `Authorization` only when the new request is authorised the same way.

## Decision

`CacheKey.For(method, uri, credentialMaterial)` appends a hyphen and the SHA-256 of the credential material, in 64 lowercase hexadecimal digits, to the URI key. The material (`CacheableRequest.CredentialMaterialOf`) is a labelled line for each of: the `-u` credentials, the URL's user information, an `Authorization` request header, the `--oauth2-bearer` token and the `--aws-sigv4` value. A request with none of them has the key it always had, so the behaviour for requests without credentials is unchanged.

Consequences:

- A response is reused only for a request with the same credentials. A wrong password, another user or no credentials misses, reaches the origin and is stored, if storable, under its own key. A response stored without credentials is not served to a request that has some.
- Neither a credential nor anything it can be read back from reaches the directory: file names hold the hash, and the entry files hold only the response. A hash of a low-entropy secret can be guessed offline by someone who can read the directory and the URL, but that reader can already read the stored response the credential unlocked.
- An unsafe method invalidates the entries of every credential for the target URI (BL-6382): `CacheDirectory.RemoveEntries` deletes every file that starts with the URI key.
- `--httpsig-*` settings and cookies are not credential material: a signature is made per request, and cookies are not part of an `Authorization` check. Another extension that signs by hook changes the request after this hook sees it.

Not chosen: refusing to store a response to a request with `Authorization` (`ResponseStorability` with `isSharedCache: true`). It would stop a script that runs as one account from using the cache at all.
