---
id: BL-6604
title: Fix Surly bug: an SSH server with an ed25519 host key fails the key exchange (exit 2)
priority: High
assignee: Claude
pipeline: feature
depends-on: []
touches: [Wire/Ssh/Curl.Ssh.UnitLibrary]
requirement: none
created: 2026-12-09
completed: 2026-12-09
---
# BL-6604 — Fix Surly bug: an SSH server with an ed25519 host key fails the key exchange (exit 2)

## Goal

`curl -sS -k -u alice:s3cret scp://127.0.0.1:<p>/a.txt` against an SSH server whose only host key is ed25519 completes the key exchange and prints the file, exit 0, from the `curl` command and from Curl.Api.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-09T1223-Curl-bug-report.md` (Surly commit e4856eca), re-run 2026-12-09 against Curl v0.4.0-preview.15 (84fd97cf7d), win-x64, with Surl v0.1.18 as the server; reference C curl 8.18.0 (libssh2 1.11.1) and OpenSSH 10.5p1.

Finding 1 (High). Repro: `ssh-keygen -q -t ed25519 -N "" -f host_key`; `surl --directory store --hostkey host_key -u alice:s3cret scp://0.0.0.0:47816/`; `curl -sS -k -u alice:s3cret scp://127.0.0.1:47816/a.txt`. Observed: `curl: (2) Failure establishing ssh session: -5, Unable to exchange encryption keys`, exit 2 (Curl.Api: the same through CurlException). Expected: prints `x`, exit 0; C curl 8.18.0 and OpenSSH reach the same server. With an RSA 3072 host key it works. Likely cause: the SSH layer does not offer `ssh-ed25519` in server_host_key_algorithms, or a kex that pairs with it, or fails verifying an ed25519 host signature. Ed25519 is hand-built in the solution (CLAUDE.md); check the KEXINIT algorithm lists and the host-key signature verification path, and libssh2 1.11.1's default host key order. Write a focused unit test with a recorded or in-memory ed25519-host-key exchange.

Once fixed on `master` with CI green, the interactive session tags the next `v0.4.0-preview.N` and messages the `surly-*` session (CLAUDE.md standing rule).

## Acceptance criteria

- [x] The repro against an ed25519-only server prints `x` and exits 0 (verify live against `surl` if it is installed, otherwise say so in Notes).
- [x] A focused unit test in `Curl.Ssh.UnitTests` pins a key exchange with an ed25519 host key.
- [x] `-v` lists the host key algorithms in the order libssh2 1.11.1 offers them, or Notes say why not.
- [x] `dotnet build -warnaserror` is clean and the affected `.UnitTests` projects are green; the four quality gates hold.

## Notes

- Cause: on Windows Curl sent the WinCNG `KEXINIT` (ADR-0122, kept by ADR-1273), whose host-key list is RSA only, so an Ed25519-only server shared no host-key algorithm (-5). The Ed25519 verifier itself was fine (the OpenSSL preset already agrees it on Linux and macOS).
- Fix (ADR-1589, supersedes ADR-1273 for Windows): `SshAlgorithmPreferences.WindowsReference` now ends its host-key list with `ssh-ed25519,ssh-ed25519-cert-v01@openssh.com`. An `ssh-ed25519` known_hosts entry now narrows to it on Windows rather than exit 79.
- Order (criterion 3): the two names go after the RSA names, not before them as libssh2 1.11.1 on OpenSSL lists them. First would make every Windows connection to a server with both keys agree Ed25519 where the Windows curl agrees RSA, breaking `--hostpubsha256`/`--hostpubmd5` pins of the RSA key and known_hosts files written by the Windows curl. `-v` lists them in that order.
- Tests: `SshTransportTests.ExchangeKeysAsync_WindowsPresetAgainstAnEd25519OnlyServer_AgreesSshEd25519AndVerifiesItsSignature` runs a whole key exchange with the Windows preset against an Ed25519-only server (signature verified); `NegotiateAlgorithmsAsync_WindowsPresetAgainstAServerWithRsaAndEd25519Keys_StillAgreesRsa` pins the order; `SshAlgorithmPreferencesEd25519HostKeyTests` pins the list and the narrowing.
- Live repro (criterion 1): `surl` is not installed on this machine, so the repro was not run live; the scripted in-memory exchange above stands in for it.

## Log

- 2026-12-09: Created.
- 2026-12-09: Backlog -> Doing. Criteria at claim: 0aff0ff5 aa5cf559 d5e282ed 15b77c90.
- 2026-12-09: Doing -> Done. Windows preset offers ssh-ed25519 after the RSA host keys (ADR-1589); focused key-exchange tests in Curl.Ssh.UnitTests
