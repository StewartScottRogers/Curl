---
id: BL-6718
title: Apply --knownhosts, --hostpubsha256 and -k to the --ssh-jump jump host (Surly report 2026-12-10T2315 #3)
priority: Normal
assignee: Claude
pipeline: feature
depends-on: []
touches: [Extended/Features/SshJump/Curl.Extension.SshJump.UnitLibrary]
requirement: none
created: 2026-12-10
completed:
---
# BL-6718 — Apply --knownhosts, --hostpubsha256 and -k to the --ssh-jump jump host (Surly report 2026-12-10T2315 #3)

## Goal

A jump host can be trusted without touching the user's own known-hosts file. Decided by Claude under Stewart's delegation: ADR-1167 does not keep the current behaviour. `--knownhosts <file>` is the file the jump host's key is checked against (as for SFTP and SCP); `-k` skips the jump host's key check as it does for SFTP and SCP; `--hostpubsha256` applies to the jump host when the target URL is not itself SSH (with an `sftp://`/`scp://` target it stays the target's pin). Write a new ADR superseding that part of ADR-1167 and keep `--ai-help` and `--extended-help` right.

## Context

Reported by the Surly book: Z:\repos\Surly\Documentation\Bug-Reports\2026-12-10T2315-Curl-bug-report.md (Surly commit 6cea0004), against Curl v0.4.0-preview.17 (Windows, Schannel). Surly-reported fixes get the next numbered preview tag once they reach a green master (CLAUDE.md, Git and GitHub). This is an extension: test it against its specification and ADR, not against curl.

Repro: With `HOME` pointing at a folder with no known_hosts and `--knownhosts jumper/.ssh/known_hosts` trusting the jump host: `curl --knownhosts jumper/.ssh/known_hosts --ssh-jump alice:s3cret@127.0.0.1:2222 http://127.0.0.1:8080/hello.txt` exits 60. The same with `--hostpubsha256 <sha256>` and with `-k`.

## Acceptance criteria

- [ ] The repro with `--knownhosts` succeeds; with a file that does not trust the key it exits 60.
- [ ] `--hostpubsha256` with the jump host's key and an http target succeeds; a wrong pin exits 60.
- [ ] `-k` skips the jump host's key check.
- [ ] An ADR records the decision and supersedes the matching part of ADR-1167; `--ai-help` and `--extended-help` describe the new behaviour.
- [ ] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour; platform-neutral.
- [ ] `Curl.Conformance.Extended.UnitTests` passes, and changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [ ] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

## Log

- 2026-12-10: Created.
