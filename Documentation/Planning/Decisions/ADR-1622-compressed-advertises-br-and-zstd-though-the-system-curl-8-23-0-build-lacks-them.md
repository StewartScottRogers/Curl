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
