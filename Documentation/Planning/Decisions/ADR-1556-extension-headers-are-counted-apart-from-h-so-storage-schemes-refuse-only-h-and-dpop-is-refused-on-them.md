# ADR-1556: Extension headers are counted apart from `-H`, so the storage schemes refuse only `-H`, and `--dpop` is refused on them

- Status: Accepted
- Date: 2026-12-07
- Task: BL-6519
- Decided by Claude under Stewart's delegation.
- Amends the EXT-156 refusal (`RequestHeaderOptionRefusal`, BL-6463); keeps ADR-1134's rule that `--otel-endpoint` never changes what curl does.

## Context

The EXT-156 fix made `s3`, `gs`, `az`, `abfs`, `abfss` and `oci` refuse `-H` with exit 4, because their requests are built
and signed from the URL alone. It tested `context.Http.Headers.Count > 0`, but that list also holds the headers extension
transfer hooks add: `traceparent` (`--otel-endpoint`), `DPoP` (`--dpop`), `Content-Digest` and `Repr-Digest`
(`--content-digest`) and the `Sec-CH-UA*` hints (`--client-hints`, on https and loopback URLs). So one such option in
`.curlrc` broke every storage transfer with "does not support -H" although no `-H` was given (fitness finding EXT-162).

## Decision

- `HttpRequestOptions.ExtensionHeaderCount` says how many of the last `Headers` a hook added. `WithRequestHeaders` and the
  hooking handler's `RequestHeadersFor` merge both go through one `WithExtensionHeaders`, which appends and counts. The
  refusal compares `Headers.Count` with that count, so only `-H` refuses. No extension references another and none
  needs to know the storage schemes for this.
- `--otel-endpoint`, `--client-hints` and `--content-digest` on a storage scheme succeed; their headers are left unsent
  because the signed request carries no custom header, and the hook's span is still exported (a storage transfer is an
  HTTP transfer to the hook), so ADR-1134's "never changes what curl does" holds.
- `--dpop` is refused on those six schemes with exit 2 (`CurlExitCode.FailedInit`, as the OAuth2 hook refuses
  `--dpop` on `az://`), the message `--dpop cannot be used with <scheme>://: that scheme signs its own requests and sends
  no DPoP proof.`, since a proof that is never sent is a security option silently doing nothing.
- `--extended-help` for `dpop`, `client-hints`, `content-digest` and `otel` says what each does on these schemes.

## Consequences

`FitnessExt162Tests` (the refusal), `ExtensionHeaderCountTests` (the count, through both paths) and
`DpopStorageSchemeRefusalTests` pin it. Not measured against a mock server or the published binaries. A future hook that
adds headers through either path is counted without change.
