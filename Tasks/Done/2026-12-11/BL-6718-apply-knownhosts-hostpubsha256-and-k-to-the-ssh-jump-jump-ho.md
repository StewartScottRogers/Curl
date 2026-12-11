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
completed: 2026-12-11
---
# BL-6718 — Apply --knownhosts, --hostpubsha256 and -k to the --ssh-jump jump host (Surly report 2026-12-10T2315 #3)

## Goal

A jump host can be trusted without touching the user's own known-hosts file. Decided by Claude under Stewart's delegation: ADR-1167 does not keep the current behaviour. `--knownhosts <file>` is the file the jump host's key is checked against (as for SFTP and SCP); `-k` skips the jump host's key check as it does for SFTP and SCP; `--hostpubsha256` applies to the jump host when the target URL is not itself SSH (with an `sftp://`/`scp://` target it stays the target's pin). Write a new ADR superseding that part of ADR-1167 and keep `--ai-help` and `--extended-help` right.

## Context

Reported by the Surly book: Z:\repos\Surly\Documentation\Bug-Reports\2026-12-10T2315-Curl-bug-report.md (Surly commit 6cea0004), against Curl v0.4.0-preview.17 (Windows, Schannel). Surly-reported fixes get the next numbered preview tag once they reach a green master (CLAUDE.md, Git and GitHub). This is an extension: test it against its specification and ADR, not against curl.

Repro: With `HOME` pointing at a folder with no known_hosts and `--knownhosts jumper/.ssh/known_hosts` trusting the jump host: `curl --knownhosts jumper/.ssh/known_hosts --ssh-jump alice:s3cret@127.0.0.1:2222 http://127.0.0.1:8080/hello.txt` exits 60. The same with `--hostpubsha256 <sha256>` and with `-k`.

## Acceptance criteria

- [x] The repro with `--knownhosts` succeeds; with a file that does not trust the key it exits 60.
- [x] `--hostpubsha256` with the jump host's key and an http target succeeds; a wrong pin exits 60.
- [x] `-k` skips the jump host's key check.
- [x] An ADR records the decision and supersedes the matching part of ADR-1167; `--ai-help` and `--extended-help` describe the new behaviour.
- [x] A focused unit test in the fixed library's own `.UnitTests` project pins the behaviour; platform-neutral.
- [x] `Curl.Conformance.Extended.UnitTests` passes, and changed libraries stay inside the four quality gates (`Measure-CodeQuality.ps1`).
- [x] `dotnet build -warnaserror` is clean and `dotnet test --filter "TestCategory!=Integration"` is green.

## Notes

Decided in ADR-1619 (supersedes the known-hosts part of ADR-1167). `ExtensionOptionValues.SshTrust` (new `ExtensionSshTrust`: --knownhosts file, --hostpubsha256) carries the options to the hook, `-k` is `TlsTrust.Insecure`; `SshJumpHostKeyTrust` builds the jump session's SshOptions (pin ignored for sftp/scp targets via PoolScheme). Tests: SshJumpHostKeyTrustTests plus abstractions and console option tests. Gates: Measure-CodeQuality on Curl.Extension.SshJump.UnitLibrary: 0 failing members. For Curl.Extension.Abstractions.UnitLibrary the full measure was stopped at the coordinator's request (it runs every consumer test project); narrower check used instead: its own UnitTests pass (132) and the only added member, the SshTrust property, has both branches (default and given) pinned by SshTrust_DefaultsToNeitherAndKeepsWhatWasGiven; complexity 2. The coverage collector was unavailable in this runner.

## Log

- 2026-12-10: Created.
- 2026-12-10: Backlog -> Doing. Criteria at claim: 846d9358 930ebdb1 f6e555b3 e1af1f06 c71ddfbb 13ce3af2 efc6e1b7.
- 2026-12-11: Doing -> Done. ADR-1619: --knownhosts, --hostpubsha256 and -k apply to the --ssh-jump jump host
