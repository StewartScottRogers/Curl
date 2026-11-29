# ADR-1500: The curl tool follows no redirect for an ftp URL

- Status: Accepted
- Date: 2026-11-28
- Decided by Claude under Stewart's delegation (BL-6127).

## Context

An `ftp` URL forwarded through an HTTP proxy is answered with HTTP, so the answer can be a
redirect. Real curl 8.22.0 (Schannel, measured on Windows with `Record-CurlExchange.ps1`) given
`-L` or `--follow` for such a URL sends one request, writes the 3xx response's body, exits 0 and
prints the 3xx as `%{response_code}`, the target as `%{redirect_url}` and 0 as `%{num_redirects}`,
whatever `--max-redirs`, `--proto-redir` or the target's scheme say. The same curl given an `http`
URL follows a redirect answered to an `ftp` hop of that chain. So libcurl follows such a redirect;
the tool does not ask it to, because it sets the HTTP options, `CURLOPT_FOLLOWLOCATION` among
them, according to the scheme of the transfer's URL.

## Decision

- `Curl.Console` sets `EngineTransferSettings.IgnoresFollowLocation` for a transfer whose URL is
  `ftp`, and `HttpRequestOptionsMapping` then leaves `HttpRequestOptions.FollowRedirects` unset,
  so the HTTP handler and `RedirectFollower` treat the transfer as one given no `-L`.
- A library handle (`Libcurl`, `Curl.Api`) is unchanged: `CURLOPT_FOLLOWLOCATION` is followed for
  an `ftp` URL, as libcurl follows it.
- `RedirectFollower` is not changed: a rule in it would apply to the library too.

The rule is the same on every platform: it is the tool's, not the TLS backend's.

## Consequences

A redirect from an `http` URL to an `ftp` one, and any redirect answered to that `ftp` hop, is
still followed. The other options curl's tool sets by scheme are not covered by this decision.
