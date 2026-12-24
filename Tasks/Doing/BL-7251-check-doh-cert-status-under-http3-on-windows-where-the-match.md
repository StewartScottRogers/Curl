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
completed:
---
# BL-7251 — Check --doh-cert-status under --http3 on Windows, where the matching curl refuses a revoked or missing staple

## Goal

On Windows, `--http3 --doh-cert-status` refuses a DoH server whose OCSP staple is revoked or missing, as curl 8.24.0 does.

## Context

Found by session lane 3 beside BL-7232 (ADR-1822), which left `--doh-cert-status` out. `TlsClientOptionsMapping.DohOf` drops the option on Windows whatever the HTTP version.

Measured on 2026-12-23 with the official curl 8.24.0 (LibreSSL) against a DoH server on nginx whose staple is good, revoked or missing: under `--http3` curl gives
exit 0, 6 and 6, Curl 0, 0 and 0. With `--doh-insecure` curl gives 6 in all three, Curl 0. Without `--http3` the curl to match is the Schannel build, which ignores the option (ADR-0849).

## Acceptance criteria

- [ ] On the Schannel build, `--http3 --doh-cert-status` gives curl 8.24.0's exit codes for a good, a revoked and a missing staple, with and without `--doh-insecure`.
- [ ] `--doh-cert-status` without `--http3` on the Schannel build stays ignored (ADR-0849).
- [ ] A kept DoH connection whose status was not checked does not serve a transfer that has it checked.
- [ ] Unit tests pin all three, and an ADR amends ADR-0849 and ADR-1822.
- [ ] Changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).

## Notes

Handoff (2026-12-23, before a reboot). Code, tests, ADR-1840 and Internals are written, in the local commit "fix(engine): BL-7251 ..." on the lane 3
work branch. NOTHING is built, tested, formatted or measured for quality yet. Measured with curl 8.24.0 before the fix (`handoff/lane-3/doh`).
Next step: build and test Curl.Engine.UnitTests, Curl.Console.UnitTests and Curl.Conformance.UnitTests, run the gates for Curl.Engine.UnitLibrary and
Curl.Console, and compare the built curl with `doh.ref.txt` (the nginx container of `doh.ps1` must be made again). Then push.

Update (2026-12-23, later, lane 3): rebased and built with -warnaserror. Curl.Engine.UnitTests (3,689), Curl.Console.UnitTests (3,935) and Curl.Conformance.UnitTests (4,712)
pass. curl 8.24.0 was measured again and matches `doh.ref.txt` in all 36 cases. The built curl was NOT compared: listing `Curl.Console/bin` was denied
(`Read(./**/bin/**)` in `.claude/settings.json`), so the lane stopped. Still to do: that comparison, seeing the new tests fail without the fix, the gates, the format, the push.

## Log

- 2026-12-23: Created.
- 2026-12-23: Backlog -> Doing. Criteria at claim: 96615913 e30fcee4 ef0f764a e4ace8d5 c271975f.
