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
