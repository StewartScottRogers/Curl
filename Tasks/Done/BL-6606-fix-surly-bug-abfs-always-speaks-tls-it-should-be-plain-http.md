---
id: BL-6606
title: Fix Surly bug: abfs always speaks TLS; it should be plain HTTP like Hadoop ABFS, with abfss for TLS
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Protocols/AzureStorage]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6606 — Fix Surly bug: abfs always speaks TLS; it should be plain HTTP like Hadoop ABFS, with abfss for TLS

## Goal

`abfs://` connects with plain HTTP and `abfss://` with TLS, as in the Hadoop ABFS driver, and the azure-storage extended help says so.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-09T1223-Curl-bug-report.md` (Surly commit e4856eca), re-run 2026-12-09 against Curl v0.4.0-preview.15 (84fd97cf7d), win-x64, with Surl v0.1.18 as the server; reference C curl 8.18.0 (libssh2 1.11.1) and OpenSSH 10.5p1.

Finding 3 (Medium). Repro: `surl --directory store --user :t0ken-abc abfs://127.0.0.1:47811/`; `curl -sS --oauth2-bearer t0ken-abc abfs://data@127.0.0.1:47811/hello.txt`. Observed: `curl: (35) schannel: next InitializeSecurityContext failed: SEC_E_INVALID_TOKEN` - Curl starts TLS against a plain listener (`http://127.0.0.1:47811/data/hello.txt` answers 401 over plain HTTP); `--proto-default http` does not help. Expected: abfs plain, abfss TLS (Hadoop ABFS: the two schemes differ only in that); Surl's abfs listener is plain by design (Surl ADR-0109 decision 6). Also `curl --extended-help` (azure-storage) does not say which scheme uses TLS. This is an extended protocol (ADR-0999), tested against its specification - Hadoop's ABFS scheme definitions - not curl. Record the decision in an ADR (Decided by Claude under Stewart's delegation), and keep each scheme's default port consistent (80 vs 443).

Once fixed on `master` with CI green, the interactive session tags the next `v0.4.0-preview.N` and messages the `surly-*` session (CLAUDE.md standing rule).

## Acceptance criteria

- [x] `abfs://` uses plain HTTP and `abfss://` uses TLS; a unit test pins each scheme's transport choice.
- [x] The azure-storage `--extended-help` text (and `--ai-help` if it covers the scheme) says abfs is plain and abfss is TLS.
- [x] An ADR records the decision.
- [x] `dotnet build -warnaserror` is clean and the affected `.UnitTests` projects are green; the four quality gates hold.

## Notes

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 0c8c0c82 8c66269f a4f7477c 15b77c90.
- 2026-12-09: Doing -> Done. abfs:// is plain HTTP on port 80 and abfss:// TLS on 443 as in Hadoop's ABFS driver; help text, ADR-1591 and unit tests say so
