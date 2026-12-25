# ADR-1614: --cache-dir keys the -b cookie strings and leaves a transfer that reads a cookie file uncached (BL-6707)

Decided by Claude under Stewart's delegation.

## Status

Accepted; extended by ADR-1811 to every transfer whose cookie engine is on

## Context

Fitness finding EXT-210: with a server that answers `Cache-Control: private, max-age=600` and no `Vary`, `curl --cache-dir cd2 -b s=1 URL` stored the response, and the same command with `-b s=2`, with no `-b`, and with `-b jar2.txt` after `-b jar1.txt` were all answered from that entry; the origin only ever saw `Cookie: s=1`. The same requests with `-H "Cookie: s=1"` and `-H "Cookie: s=2"` each reached the origin, because ADR-1571 keys a `-H` `Cookie` field ("a session cookie authenticates as a key does"). ADR-1541 left the cookie engine's cookies out of the key, so the two ways of sending the same `Cookie` field behaved differently, and one session's private response was served to another session and to anonymous requests.

The `--cache-dir` hook sees the request's `-b name=value` strings (`HttpRequestOptions.CookieStrings`) but not the cookie store: which of a cookie file's cookies a request carries is chosen inside the HTTP handler, by domain, path, `Secure` and expiry, and the store changes as responses arrive.

## Decision

- The `-b name=value` strings a request sends join ADR-1541's credential material under their own `cookie=` line, so `-b s=1`, `-b s=2` and no `-b` each have their own entry and a repeat of `-b s=1` still hits. They are keyed only when the request sends them (`SendsCookieStrings`), as it does unless a followed redirect leaves them out.
- A transfer that reads a `-b` cookie file (`HasCookieFiles`) is not a cacheable request: `CacheableRequest.TargetUriOf` gives no target, so the hook neither answers it from the directory nor stores its response. The hook cannot know which of the file's cookies the request carries, and any key it could build without that (the file's path, the whole file's bytes) would either reuse one session's response for another or depend on cookies the request does not send.

A miss costs a fetch; serving another session's response is silent wrong operation, so the cookie file case fails towards the miss.

Not chosen: keying the cookie file's path, which serves a response fetched before a login to the request after it when one file is both `-b` and `-c`; hashing the cookie file's bytes, which reads a file (or standard input, for `-b -`) the cookie engine reads again; and handing the cookie store to the extension, which would widen `ITransferContext` for one extension and still leave the store changing within the transfer.
