# ADR-1624: Upstream cases 2305, 316 and 409 differ on Windows only because the System32 curl lacks brotli, zstd and the public suffix list

- Status: Accepted
- Date: 2026-12-11
- Decided by Claude under Stewart's delegation (BL-6322 GF-0038, BL-6326 GF-0073, BL-6327 GF-0077).

## Context

`Gap/Tools/Measure-ReferenceCrossCheck.ps1` runs these cases through the Windows reference
`C:\Windows\System32\curl.exe` 8.23.0 (`Features: ... libz ...`: no brotli, no zstd, no PSL) and through
Curl; the in-process harness passes all three. Measured again with `Record-CurlExchange.ps1` on 2026-12-11:

- test2305 (`--compressed`, two gzip members): both exit 23 "Multi-member gzip response not supported". The
  requests differ only at `Accept-Encoding`: reference `deflate, gzip`, Curl `deflate, gzip, br, zstd`
  (ADR-1622: curl advertises exactly what it was built with). The case strips that header.
- test316 (brotli body over 16384 bytes): the reference exits 61 "Unrecognized content encoding type" and
  cannot decode brotli; Curl decodes it, exit 0. The case requires the `brotli` feature.
- test409 (`-b` file with `.co.uk` and `foo.co.uk` cookies): the reference, without PSL, sends
  `Cookie: good=allowed; bad=not-allowed`; Curl, which carries the public suffix list, drops the
  `.co.uk` cookie and sends `Cookie: good=allowed`, as the case's `<verify>` and a PSL build expect.
  The case requires the `PSL` feature.

## Decision

1. No product change: each difference is the reference build's missing feature, and Curl matches what a build
   with the feature does (the Linux and macOS references are built with brotli, zstd and libpsl, so those
   platforms measure `match`).
2. Under the platform rule (ADR-0505) the three cases are excluded on Windows. The line to add to
   `Gap/Baselines/platform-exclusions.json` (Gap/ is a guarded path, landed by the audit branch):
   `{ "key": "behaviour:test2305", "platform": "windows", "reason": "decided:ADR-1624" }`, and the same
   for `behaviour:test316` and `behaviour:test409`.

## Consequences

Curl's `Accept-Encoding`, brotli decoding and PSL cookie filtering are unchanged; ADR-1622 stays the rule for
`Accept-Encoding`.
