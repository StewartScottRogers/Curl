# ADR-1541: --cache-dir keys an entry on a SHA-256 of the request's credentials (BL-6379)

Decided by Claude under Stewart's delegation.

## Status

Accepted

## Context

Fitness finding EXT-147: `--cache-dir` stored a response fetched with `-u alice:pa` under a key of method and target URI only, so a request with `-u bob:WRONG`, or with no credentials, was answered with alice's response and the origin never checked them. ADR-1069 made the cache a private cache (RFC 9111 §1), but one cache directory is commonly shared by scripts running as different accounts, so it acts as a shared cache, and RFC 9111 §3.5 asks a shared cache to reuse a response to a request with `Authorization` only when the new request is authorised the same way.

## Decision

`CacheKey.For(method, uri, credentialMaterial)` appends a hyphen and the SHA-256 of the credential material, in 64 lowercase hexadecimal digits, to the URI key. The material (`CacheableRequest.CredentialMaterialOf`) is a labelled line for each of: the `-u` credentials, the URL's user information, an `Authorization` request header, the `--oauth2-bearer` token and the `--aws-sigv4` value. A request with none of them has the key it always had, so the behaviour for requests without credentials is unchanged.

Other extensions add credentials in hooks that run after this one keys the request: `--user-from-keychain` reads the OS credential store, the OAuth 2.0 flows (`--oauth2-client-credentials`, `--oauth2-device`, `--oauth2-pkce`) get a token, and `--privacy-pass` answers a challenge. The cache cannot see what they add, so the material also holds a labelled line for each of those options the command line gave (`CredentialSupplyingOptions`): `--user-from-keychain`, the three flow options, `--oauth2-client-id`, `--oauth2-client-secret`, `--oauth2-scope`, `--oauth2-device-url`, `--oauth2-authorize-url` and `--privacy-pass` (BL-6459, fitness finding EXT-147 again). It names them rather than referencing their extensions, since an extension never references another (ADR-0999). Moving the cache hook after theirs was not chosen: it would put the cache inside the segmented download, HAR, DPoP and other hooks listed between them in `ExtensionTransferHookCatalogue`, and the DPoP hook signs every request differently. A keychain entry is keyed on its name, so a stored response stays reusable for that name if the entry's password changes; the store's owner chose that name for that identity.

Consequences:

- A response is reused only for a request with the same credentials. A wrong password, another user or no credentials misses, reaches the origin and is stored, if storable, under its own key. A response stored without credentials is not served to a request that has some.
- Neither a credential nor anything it can be read back from reaches the directory: file names hold the hash, and the entry files hold only the response. A hash of a low-entropy secret can be guessed offline by someone who can read the directory and the URL, but that reader can already read the stored response the credential unlocked.
- An unsafe method invalidates the entries of every credential for the target URI (BL-6382): `CacheDirectory.RemoveEntries` deletes every file that starts with the URI key.
- `--httpsig-*` settings and cookies are not credential material: a signature is made per request, and cookies are not part of an `Authorization` check. Another extension that signs by hook changes the request after this hook sees it.

Not chosen: refusing to store a response to a request with `Authorization` (`ResponseStorability` with `isSharedCache: true`). It would stop a script that runs as one account from using the cache at all.

## Amendment: a TLS client certificate is credential material (BL-6520, fitness finding EXT-163)

Decided by Claude under Stewart's delegation.

A response fetched with `-E alice.p12` was served to a request with no certificate and to one with `-E bob.p12`, so a server that checks the certificate (mutual TLS, or `CERT_OPTIONAL` with a per-user answer) was bypassed for every later request. A client certificate authenticates the request as `-u` does, so it joins the credential material. `ExtensionOptionValues.ClientCertificates` (`ExtensionClientCertificates`) carries the origin's `--cert` (its file or name without a trailing pass phrase), `--cert-type` and `--key`, and the HTTPS proxy's `--proxy-cert`, `--proxy-cert-type` and `--proxy-key`, set by the host as `TlsTrust` is. `ClientCertificateIdentity` makes a labelled line (`clientcert=`, `proxycert=`) of each file's name, the type lower-cased and a SHA-256 of the file's bytes, so a file replaced at the same path also misses; a name that is no readable file (a `pkcs11:` URI, a missing file) counts by its name alone. The proxy certificate counts for the same reason: a proxy that authenticates the client by certificate can make the answer depend on who connects. Neither the pass phrase nor the key's bytes enter the key, which stays a SHA-256 of the whole material. A request with no certificate has the key it always had.
