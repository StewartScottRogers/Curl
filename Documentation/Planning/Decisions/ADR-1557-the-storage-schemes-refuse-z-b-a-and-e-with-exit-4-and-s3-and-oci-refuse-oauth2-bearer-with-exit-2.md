# ADR-1557: The storage schemes refuse `-z`, `-b`, `-A` and `-e` with exit 4, and s3 and oci refuse `--oauth2-bearer` with exit 2

- Status: Accepted
- Date: 2026-12-07
- Task: BL-6527
- Decided by Claude under Stewart's delegation.
- Extends the EXT-156 refusal of `-H` (ADR-1556) and the EXT-155 refusal of the OAuth2 flows.

## Context

`s3`, `gs`, `az`, `abfs`, `abfss` and `oci` build and sign each request from the URL alone. They refused `-H` and the
request-body options, but silently dropped `-z`/`--time-cond` (the whole object downloaded although the condition said
not to), `-b`/`--cookie`, `-A`/`--user-agent`, `-e`/`--referer`, and on s3 and oci `--oauth2-bearer`, which gs and az send
(fitness finding EXT-170). An option a scheme cannot honour is refused, never silently ignored.

## Decision

- `UnsentRequestOptionRefusal` (Curl.Protocol.Abstractions) names `-z/--time-cond`, `-b/--cookie`, `-A/--user-agent` or
  `-e/--referer` when a transfer carries one; each scheme's `*RequestMethod.RefusalOf` chains it after the `-H` refusal, so
  the transfer ends with exit 4 (`NotBuiltIn`) before any connection.
- `BearerTokenOptionRefusal` names `--oauth2-bearer`; the s3 and oci handlers return it with exit 2 (`FailedInit`), as the
  OAuth2 flows are refused there. gs and az keep sending the token.

## Consequences

`UnsentRequestOptionRefusalTests`, `BearerTokenOptionRefusalTests`, `FitnessExt170Tests` (s3) and one refusal test class
each for gs, az and oci pin it. Not measured against a mock server or the published binaries.

## Amendment (BL-6547, 2026-12-07): what the API hosts and Libcurl refuse

- Decided by Claude under Stewart's delegation.

v0.4.0-preview.14 broke every `Curl.Api` request to these schemes, under default options (Surly bug report
2026-12-07T1552): the engine gives each `Curl.Api`, `Libcurl` and `Curl.Mcp` transfer that sets no `CURLOPT_USERAGENT`
an empty user agent (libcurl sends no `User-Agent`, ADR-0659), and the refusal took any non-null one as `-A`. A
`CurlClient` whose stores were in use was refused as `-b` the same way, since the stores turn the cookie engine on with
an empty cookie file name.

- `UnsentRequestOptionRefusal` refuses only a non-empty user agent. An empty one asks for no `User-Agent` line, which
  these schemes never send, so nothing is dropped. This covers `Libcurl` and `Curl.Mcp` with no user agent set, and
  the console's `-A ""`.
- `Curl.Api` treats what the client sets for every request as a default, not as the request's own option. On `s3`,
  `gs`, `az`, `abfs`, `abfss` and `oci`, `CurlClient` drops `CurlClientOptions.UserAgent` and the client's
  `CurlClientOptions.Http` user agent, keeping only `CurlRequest.Http.UserAgent` (`SignedStorageSchemes`). The
  client's cookie store keeps its cookie list but adds no cookie file there (`CurlStores.ApplyTo`), so the stored
  cookies survive the transfer.
- What a request or handle sets itself is still refused with exit 4: `CurlRequest.Http.UserAgent`, `Cookie`,
  `CookieFiles`, `Referer` and `AutoReferer`, a time condition, and in `Libcurl` a non-empty `CURLOPT_USERAGENT` or
  `CURLOPT_COOKIE`, any `CURLOPT_COOKIEFILE`, a `CURLOPT_REFERER` or `CURLOPT_AUTOREFERER`. A cookie or referer set in
  the client's `CurlClientOptions.Http` record is still refused too, because the client asked for it by name. None of
  the API hosts sets a referer, cookie string or time condition by default.
- The console's `-A x`, `-z`, `-b` and `-e` stay refused as decided above.

`StorageSchemeDefaultUserAgentTests` (Curl.Api) and `UnsentRequestOptionRefusalTests.RefusalOf_EmptyUserAgent_IsNull`
pin it. Surly's `ua.cs` repro, run against a local build, prints preview.13's answers again.
