# ADR-1617: Diagnostic log lines redact credential query values

Status: Accepted. Date: 2026-12-10. Decided by Claude under Stewart's delegation. The list of names and the places that redact are replaced by ADR-1689.

## Context

Fitness finding EXT-205: `--log-file` wrote `Location: /k9?access_token=...` (header received) and
`following 302 to ...?access_token=...` (redirect) although ADR-0222 decision 7 says a credential is never
logged, and the request line and `url.full` (ADR-1595) already leave credential query values out.

## Decision

`CredentialQueryRedactor` in `Curl.Protocol.Abstractions` replaces the value of each credential query
parameter (ADR-1595's keys plus `token`, `auth_token`, `secret`, `access_key`) with `REDACTED`. The redirect log
and the `Location`, `Content-Location` and `Referer` header lines of the HTTP exchange log apply it after
removing user information. It lives in Abstractions because the HTTP library may not reference Core and the
OpenTelemetry extension's own copy is an extension that nothing else may reference.

## Consequences

Log lines show `access_token=REDACTED`; every key and other byte is kept.
