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
completed:
---
# BL-6604 — Fix Surly bug: an SSH server with an ed25519 host key fails the key exchange (exit 2)

## Goal

`curl -sS -k -u alice:s3cret scp://127.0.0.1:<p>/a.txt` against an SSH server whose only host key is ed25519 completes the key exchange and prints the file, exit 0, from the `curl` command and from Curl.Api.

## Context

Surly bug report `Z:\repos\Surly\Documentation\Bug-Reports\2026-12-09T1223-Curl-bug-report.md` (Surly commit e4856eca), re-run 2026-12-09 against Curl v0.4.0-preview.15 (84fd97cf7d), win-x64, with Surl v0.1.18 as the server; reference C curl 8.18.0 (libssh2 1.11.1) and OpenSSH 10.5p1.

Finding 1 (High). Repro: `ssh-keygen -q -t ed25519 -N "" -f host_key`; `surl --directory store --hostkey host_key -u alice:s3cret scp://0.0.0.0:47816/`; `curl -sS -k -u alice:s3cret scp://127.0.0.1:47816/a.txt`. Observed: `curl: (2) Failure establishing ssh session: -5, Unable to exchange encryption keys`, exit 2 (Curl.Api: the same through CurlException). Expected: prints `x`, exit 0; C curl 8.18.0 and OpenSSH reach the same server. With an RSA 3072 host key it works. Likely cause: the SSH layer does not offer `ssh-ed25519` in server_host_key_algorithms, or a kex that pairs with it, or fails verifying an ed25519 host signature. Ed25519 is hand-built in the solution (CLAUDE.md); check the KEXINIT algorithm lists and the host-key signature verification path, and libssh2 1.11.1's default host key order. Write a focused unit test with a recorded or in-memory ed25519-host-key exchange.

Once fixed on `master` with CI green, the interactive session tags the next `v0.4.0-preview.N` and messages the `surly-*` session (CLAUDE.md standing rule).

## Acceptance criteria

- [ ] The repro against an ed25519-only server prints `x` and exits 0 (verify live against `surl` if it is installed, otherwise say so in Notes).
- [ ] A focused unit test in `Curl.Ssh.UnitTests` pins a key exchange with an ed25519 host key.
- [ ] `-v` lists the host key algorithms in the order libssh2 1.11.1 offers them, or Notes say why not.
- [ ] `dotnet build -warnaserror` is clean and the affected `.UnitTests` projects are green; the four quality gates hold.

## Notes

## Log

- 2026-12-09: Created.
