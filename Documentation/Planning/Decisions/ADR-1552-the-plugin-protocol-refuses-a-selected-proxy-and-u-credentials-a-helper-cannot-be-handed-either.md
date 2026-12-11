# ADR-1552: The plugin protocol refuses a selected proxy (exit 97) and `-u` credentials (exit 4) because a helper cannot be handed either

- Status: Accepted
- Date: 2026-12-07
- Decided by Claude under Stewart's delegation (EXT-169, BL-6526).

## Context

An outside fitness review (EXT-169) found that `-x`, `ALL_PROXY` and `-u` were silently ignored for a `curl-proto-<scheme>`
helper: the helper ran, exited 0, and received neither the proxy nor the credentials. ADR-1546 says no extended protocol connects
directly when a proxy is selected. ADR-1142 gives the helper one argument (the URL) and a stdin/stdout conversation, and says
Curl's options are not passed to it; no helper is obliged to honour a proxy, so handing one a proxy in the environment would
leave a helper that ignores it connecting directly all the same.

## Decision

- `HelperProtocolHandler` refuses before it starts the helper: with a proxy selected (`ITransferContext.Proxy`, from `-x` or the
  proxy variables once `--noproxy` is applied) it fails with exit 97 (`CURLE_PROXY`, as ADR-1546) naming the scheme and the proxy
  and pointing at `--noproxy`; with `-u` credentials (`Credentials` set and no user in the URL) it fails with exit 4 naming `-u`.
- Credentials never go on the helper's command line, where a process list shows them to other users, and no environment variable
  is added: a user name in the URL reaches the helper as part of the URL as typed, as before.
- A future capability of the helper protocol (ADR-1142 says one stays compatible) may carry the proxy and credentials, and then
  lifts the refusal for helpers that announce it.

## Consequences

`--noproxy` or `NO_PROXY` still lets a helper run. A helper reads the URL's user information from the `get` or `put` line on
its standard input; its command-line argument carries the URL without its password (ADR-1597).

## Addendum (EXT-199, BL-6670)

Decided by Claude under Stewart's delegation. A bearer token (`--oauth2-bearer`) and an `-H "Authorization: ..."` header (matched case-insensitively) are credentials the helper cannot be handed either, so HelperProtocolHandler refuses them with exit 4 naming the option, before it starts the helper. The token itself is never in the message. A transfer with neither still runs.

Addendum 2 (EXT-209, BL-6706). Decided by Claude under Stewart's delegation. ADR-1571's rule applies here too: every -H header field off its known-safe list (Accept, Accept-Charset, Accept-Encoding, Accept-Language, Cache-Control, Pragma, Connection, Keep-Alive, TE, User-Agent, Referer) may carry a credential, so HelperProtocolHandler refuses it with exit 4 naming the header (`-H "X-Api-Key: ..."`), and -b (cookie strings or a cookie file) with exit 4 naming -b, before it starts the helper. The header's value is never in the message. A transfer with only safe-list headers still runs.
