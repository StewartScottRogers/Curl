# ADR-1812: `--ws-extended-connect` sends the request options, uses the proxy and refuses what it cannot carry

- Status: Accepted; amends ADR-1111
- Date: 2026-12-23
- Decision: Decided by Claude under Stewart's delegation (BL-7166, EXT-291)

## Context

`--ws-extended-connect` sent an extended CONNECT with no field from the command line and connected directly. `-u`, `-H`, `-b`, `-A`
and `--oauth2-bearer` were dropped without a message, and `-x` and `ALL_PROXY` were ignored, which shows the user's address to a
server they meant to reach through a proxy. ADR-1111 listed proxies as left out, but nothing told the user.

## Decision

- The request carries `authorization` (Bearer from `--oauth2-bearer`, else Basic from `-u`), `user-agent` (`-A`, or curl's own),
  `referer` (`-e`), `cookie` (`-b name=value`) and then each `-H` value, which replaces or removes the field of its name. A `-H` `Host`
  gives `:authority`, and `--request-target` gives `:path`. The fields HTTP/2 and HTTP/3 forbid (RFC 9113 section 8.2.2) and
  `Sec-WebSocket-Key` (RFC 8441 section 5) are not sent.
- The connection goes through the transfer's proxy, as every other transfer's does: a CONNECT or SOCKS tunnel for `h2`, CONNECT-UDP
  for `h3`. `h3` with a SOCKS proxy fails with exit 97, because the connector would go directly.
- An option the request cannot carry fails the transfer with exit 2, naming the option, before anything is connected: `-T` and the
  opening messages of `--ws-subprotocol`, `-F`, `-I`, `-X`, `-r`, `-C`, `-z`, a cookie file or jar (its cookies are chosen by curl's
  HTTP handler, which this request does not pass through), `--aws-sigv4`, `--httpsig-*`, and `-u` with a scheme other than Basic,
  which would need a challenge answered on a second request.

## Consequences

- Every extended CONNECT now names curl in `user-agent`, as curl's other requests do.
- A command that gave one of the refused options used to run without it and now fails.
- The ordinary HTTP/1.1 upgrade still sends no `Cookie` for `-b`, as curl 8.24.0 does not (measured with the verified 8.24.0 build:
  `-b c=d ws://` sends none, `-H 'Cookie: c=d'` sends it). `--ws-extended-connect` is an extension, so it follows its own rule: an
  option is sent or refused, never dropped.

Added on 2027-01-01 (BL-7732, finding EXT-359): `h3` with `--unix-socket` or `--abstract-unix-socket` is exit 96 ("HTTP/3 cannot be used over UNIX domain sockets"), as `--http3-only` is, and nothing is sent.
