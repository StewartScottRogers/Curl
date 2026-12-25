# ADR-1595 — The log hides every request header value not known to be safe, and url.full redacts OAuth and API-key query values

- **Status:** Accepted
- **Date:** 2026-12-10
- **Superseded in part:** the `url.full` key list of decision 3 is replaced by ADR-1689.
- **Task:** BL-6664

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6664.

## Context

The outside fitness review of 2026-12-10T1200 (finding EXT-192) showed `--log-level verbose --log-file` writing
`header sent X-Api-Key: APIKEYSECRET3`, `Ocp-Apim-Subscription-Key: OCPSECRET` and `X-Auth-Token: XATSECRET`, while
`Authorization` and `Cookie` showed `(value not logged)`. ADR-0222 decision 7 says a message may say a credential was sent,
never what it was, and ADR-1571 already treats every request header field not known to carry no credential as one.
The same review showed `--otel-endpoint` exporting `url.full` with `access_token=AT1SECRET&client_secret=CS1` in the query,
while the signature keys of ADR-1134 were redacted.

## Decision

1. **Request headers: a known-safe list.** `HttpExchangeLog` logs a request header's value only when the header is on
   its known-safe list: `Host`, `User-Agent`, the `Accept` family, `Cache-Control`, `Pragma`, the connection-management
   headers (`Connection`, `Proxy-Connection`, `Keep-Alive`, `TE`, `Upgrade`, `HTTP2-Settings`, `Expect`), the content
   framing headers, `Range` and the conditional `If-*` headers, `Origin`, `Date`, `Via`, `Max-Forwards`, and the URL
   headers `Referer`, `Location` and `Content-Location` (whose user-info stays redacted, BL-5378). Every other request
   header, any `-H` header included, is written `Name: (value not logged)`. A request header Curl does not know cannot be
   told apart from a credential, so it is hidden, as ADR-1571 keys it.
2. **Response headers: credential names.** A reply's headers are the server's, and most custom ones (`X-Upstream`,
   `X-Request-Id`) are what a log reader needs, so they stay logged. A response header's value is hidden when it is
   `Authorization`, `Proxy-Authorization`, `Cookie` or `Set-Cookie`, or when its name holds, ignoring case, one of the
   words `authorization`, `cookie`, `key`, `token`, `secret`, `password`, `credential`, `session` or `signature`
   (`X-Subject-Token`, `X-Auth-Token`, `X-Api-Key`).
3. **url.full.** `OtlpHttpClientSpan` redacts, beside ADR-1134's signature keys, the values of `access_token`
   (RFC 6750 section 2.3), `refresh_token`, `id_token`, `client_secret` (RFC 6749), `api_key`, `apikey` and `password`,
   matched whole and ignoring case, the key kept.

4. **The log file is owner-only (BL-6675, EXT-192).** `--log-file` is created with mode 0600 before the umask (`RunDiagnosticLog.LogFileCreateMode`), as the OAuth2 token cache (ADR-1034) and `--cache-dir` entries (ADR-1594) are, so the request lines it holds are unreadable to other local users. Windows ignores the mode.

## Consequences

A `-H` header that carries no credential but is not on the list (`X-Request-Id: 7`) is logged without its value; the name
still shows it was sent. Adding a header to the known-safe list is a one-line change with its reason.
