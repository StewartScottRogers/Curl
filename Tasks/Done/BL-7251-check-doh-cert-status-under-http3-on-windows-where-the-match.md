---
id: BL-7251
title: Check --doh-cert-status under --http3 on Windows, where the matching curl refuses a revoked or missing staple
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Transfer/Engine/Curl.Engine.UnitLibrary/TlsClientOptionsMapping.cs, Transfer/Engine/Curl.Engine.UnitLibrary/KeptDohResolver.cs, Transfer/Engine/Curl.Engine.UnitLibrary/EngineComposition.Dns.cs]
requirement: none
created: 2026-12-23
completed: 2026-12-23
---
# BL-7251 — Check --doh-cert-status under --http3 on Windows, where the matching curl refuses a revoked or missing staple

## Goal

On Windows, `--http3 --doh-cert-status` refuses a DoH server whose OCSP staple is revoked or missing, as curl 8.24.0 does.

## Context

Found by session lane 3 beside BL-7232 (ADR-1822), which left `--doh-cert-status` out. `TlsClientOptionsMapping.DohOf` drops the option on Windows whatever the HTTP version.

Measured on 2026-12-23 with the official curl 8.24.0 (LibreSSL) against a DoH server on nginx whose staple is good, revoked or missing: under `--http3` curl gives
exit 0, 6 and 6, Curl 0, 0 and 0. With `--doh-insecure` curl gives 6 in all three, Curl 0. Without `--http3` the curl to match is the Schannel build, which ignores the option (ADR-0849).

## Acceptance criteria

- [x] On the Schannel build, `--http3 --doh-cert-status` gives curl 8.24.0's exit codes for a good, a revoked and a missing staple, with and without `--doh-insecure`.
- [x] `--doh-cert-status` without `--http3` on the Schannel build stays ignored (ADR-0849).
- [x] A kept DoH connection whose status was not checked does not serve a transfer that has it checked.
- [x] Unit tests pin all three, and an ADR amends ADR-0849 and ADR-1822.
- [x] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Done by session lane 3 (2026-12-23), and compared with curl 8.24.0 on Windows against an nginx DoH server on this computer with a good, a revoked and no staple:
`dotnet run --no-build --project Hosts/Curl/Curl.Console -- -q -sS -k --cacert ca.pem --doh-cert-status [--doh-insecure] [--http3|--http3-only] --doh-url https://localhost:P/dns-query <url>`.
All 24 cases with `--http3` or `--http3-only` give curl's exit code and text. The 12 without either end 0, as the Schannel build ignores the option.
Commit: "fix(engine): BL-7251 check --doh-cert-status under --http3 on Windows". Decision: ADR-1840, amending ADR-0849 and ADR-1822.
Cause: TlsClientOptionsMapping.DohOf dropped the option on Windows whatever the HTTP version. A kept DoH connection now serves only a transfer with the same DoH TLS settings (KeptDohResolver).
Checks: the new tests fail without each fix (3 failures without the HTTP/3 check, 1 without the comparison of the kept connection's settings).

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 96615913 e30fcee4 ef0f764a e4ace8d5 c271975f.
- 2026-12-23: Doing -> Done. CI run 51504723772 passed
