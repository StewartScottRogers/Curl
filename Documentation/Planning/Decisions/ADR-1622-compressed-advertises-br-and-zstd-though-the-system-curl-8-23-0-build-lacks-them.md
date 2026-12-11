# ADR-1622 — `--compressed` keeps advertising `deflate, gzip, br, zstd` though the Windows system curl 8.23.0 build lacks br and zstd

- **Status:** Accepted
- **Date:** 2026-12-11

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), in BL-6312 (GF-0017).

## Context

`Gap/Tools/Measure-ReferenceCrossCheck.ps1` sends upstream cases 223 and 328 (`--compressed`)
through both real binaries and compares the raw request bytes. They differ at the
`Accept-Encoding` line: Curl sends `deflate, gzip, br, zstd` (ADR-0287), the reference
`C:\Windows\System32\curl.exe` 8.23.0 (`Features: ... libz ...`, no `brotli`, no `zstd`) sends
`deflate, gzip`. curl advertises exactly the codings it was built with, so the difference comes from the
reference build's feature set, not from a Curl defect. Upstream's own cases agree: both strip the
header (`<strip>`, `<strippart>`), and the in-process harness measures both cases `match`.
ADR-0287 measured the mingw64 and Linux builds, which carry brotli and zstd, and send the four tokens.

## Decision

1. Curl keeps sending `deflate, gzip, br, zstd` on every platform. It decodes all four
   (the BCL's Brotli decoder, the hand-built Zstandard decoder), and `curl -V` lists `brotli` and `zstd`,
   so the header is true of this binary, as it is of a curl built with them.
2. A request difference confined to the `Accept-Encoding` token list, against a reference whose `-V`
   features lack `brotli` or `zstd`, is the reference build's difference, not a gap.
3. No product code changes; cases 223 and 328 (and 220, 221, 224, BL-6332) are unaffected.

## Addendum (BL-6332, GF-0115, 2026-12-11)

BL-6332's remaining cross-check differences are the same reference-build difference, measured again
on Windows against `C:\Windows\System32\curl.exe` 8.23.0 (libz only):

- test220, test221 and test224 (`--compressed`, gzip): the requests differ only at `Accept-Encoding`
  (`deflate, gzip` against `deflate, gzip, br, zstd`); the replies are identical gzip.
- test315 (brotli) and test397 (zstd): the same request line, and the reference build cannot decode the
  reply (exit 61, "unrecognized content encoding"), where Curl decodes it. Both cases need `brotli` or
  `zstd` in `curl -V`, which the reference lacks.
- test491: the stderr differs only in the closing hint, `try 'curl --help'` (reference, built without
  the manual) against `try 'curl --help' or 'curl --manual'` (Curl, which carries the manual, as every
  curl with the built-in manual prints). Request bytes, stdout and exit code 26 are identical.

No product code changes. test316 is BL-6322's (GF-0038) and untouched here.
