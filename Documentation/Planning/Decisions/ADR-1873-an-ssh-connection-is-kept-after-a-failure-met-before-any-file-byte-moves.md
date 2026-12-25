# ADR-1873: An SFTP or SCP connection is kept after a failure met before any file byte moves

- **Status:** Accepted
- **Date:** 2026-12-24
- **Task:** BL-7192 (fitness finding STD-603). Amends ADR-0865.

Decided by Claude under Stewart's delegation.

## Context

ADR-0865 kept an SSH connection for the next URL only after a successful transfer, so a URL after a missing file
connected and logged in again.

curl 8.24.0 (the official Windows build, libssh2 1.11.1), measured on 2026-12-24 against OpenSSH 10.3, reuses the
connection after: a missing file or folder (78), a refused upload or unreadable file (9, 25), an upload to a
directory (79, `Upload failed`), `-C` or `-r` past the end (33) and a refused `-Q` command (21). It opens a new one
after: a download of a directory (79, `Error in the SSH layer`), `--max-filesize` (63), a failed write of `-o` (23)
and `-m` (28).

## Decision

The session is kept after a success, after exit 9, 21, 25, 33, 36, 70, 73 or 78, and after exit 79 with a message of
its own. Every other outcome ends it, as does an SFTP session that cannot start. Exits 36, 70 and 73 were not
measured: curl meets them before any file byte moves, like the measured ones. A SCP download the server refuses
closes its channel before the failure goes on, so the next transfer's channel reads nothing of it.

A kept session serves only the same user, password, key files and pass phrase, as before, and now also only the same
known-hosts file, `--hostpubmd5`, `--hostpubsha256` and libcurl host key callbacks. curl 8.24.0 reuses the connection
when `--next` changes `--hostpubsha256` or `--hostpubmd5` to a hash the server does not have (measured the same day),
so the new pin is never checked; Curl connects again and checks it.

## Consequences

- A broken connection reports `Error in the SSH layer` or a libssh2 step's message with exit 2 or 18, and is not
  kept. A broken connection during an SCP upload's start reports exit 25 and is held; the
  connection cache drops it when it finds it dead before reuse.
