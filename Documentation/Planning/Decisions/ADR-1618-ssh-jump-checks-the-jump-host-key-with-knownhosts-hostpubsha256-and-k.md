# ADR-1618 — --ssh-jump checks the jump host's key with --knownhosts, --hostpubsha256 and -k

- **Status:** Accepted
- **Date:** 2026-12-10

Decided by Claude under Stewart's delegation (root `CLAUDE.md`, "Decisions"), at the Surly book's request (BL-6718).

Supersedes the part of ADR-1167 that says the jump host's key is checked against `.ssh/known_hosts` under the home directory and nothing else.

## Context

The Surly book reported that `curl --knownhosts jumper/.ssh/known_hosts --ssh-jump alice:s3cret@127.0.0.1:2222 http://127.0.0.1:8080/hello.txt` exits 60 with no `known_hosts` in `HOME`: the extension ignored `--knownhosts`, `--hostpubsha256` and `-k`, so a jump host could be trusted only through the home directory's file.

## Decision

- **`--knownhosts <file>`** is the file the jump host's key is checked against, as for SFTP and SCP. Without it the check reads `.ssh/known_hosts` under `HOME` (else `USERPROFILE`), as before. A file that does not hold the key fails the transfer with exit 60.
- **`-k`** skips the jump host's key check, as it does for SFTP and SCP. It is the same `-k` that skips TLS verification.
- **`--hostpubsha256 <sha256>`** pins the jump host's key when the target URL is not `sftp://` or `scp://`; a wrong pin fails with exit 60, and the known-hosts file is not consulted, as for SFTP. With an SSH target the pin stays the target's: the target's own SSH session runs over the channel and checks it, and the jump host is then checked against the known-hosts file alone.
- **How the values arrive.** `ExtensionOptionValues` carries them as `SshTrust` (`ExtensionSshTrust`: the `--knownhosts` file and the `--hostpubsha256` value), beside `TlsTrust`, whose `Insecure` is `-k`. The hook reads them when it is activated.
- **Left as ADR-1167 has it.** `--hostpubmd5` does not apply to the jump host; the password, agent and key file authentication is unchanged.

## Consequences

`--extended-help` and `--ai-help` describe the three options under `--ssh-jump`. ADR-1167's "The session to the jump host" paragraph is marked as superseded here.
