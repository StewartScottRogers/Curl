# ADR-1536: scp and sftp connect before they look for a known-hosts file

- Status: Accepted
- Date: 2026-12-02
- Decided by Claude under Stewart's delegation (BL-6267, gap finding GF-0114).

## Context

ADR-0242 (BL-576) measured curl 8.21.0: with no `-k`, no `--knownhosts`, no host key
fingerprint and no `.ssh/known_hosts` to find, the tool printed `curl: Could not find a
known_hosts file` and exited 2 before any connection. The gap analysis against curl 8.23.0 on
Windows (GF-0114) found `curl scp://127.0.0.1:1/` and `curl sftp://127.0.0.1:1/` exit 7 on the
reference, where Curl exited 2.

Measured 2026-12-02 with the 8.23.0 reference (mingw, Schannel, libssh2 1.11.1, no `HOME`, no
`~/.ssh`):

- `curl -v sftp://127.0.0.1:1/` connects first: `Failed to connect ... Could not connect to
  server`, exit 7. No `Could not find a known_hosts file` line, and no `Warning:` line with
  `--hostpubmd5`.
- Against a listener that sends only a banner, the transfer gets as far as libssh2, whose `-v` lines
  are `SSH: failed to read known hosts from \.ssh\known_hosts` and `SSH: did not find host
  '127.0.0.1' in '\.ssh\known_hosts'`, then exit 2 from the failed key exchange.
- `--libcurl` writes `CURLOPT_SSH_KNOWNHOSTS` for that default path whether or not the file
  exists: `"\.ssh\known_hosts"` with no `HOME`, `"C:\hh\.ssh\known_hosts"` with `HOME=C:\hh`;
  `CURL_HOME`, `USERPROFILE` and `APPDATA` do not change the fallback.

## Decision

- A missing known-hosts file is no failure in the tool and prints nothing, with or without a
  fingerprint. `TransferPerformer.ResolveSshOptions` takes the `--knownhosts` file, else a file the
  search (`SshKnownHostsFileSearch.Find`) reads, else `SshKnownHostsFileSearch.DefaultPath`:
  `HOME` (or nothing), curl's directory separator, `.ssh/known_hosts` (with backslashes on Windows).
- The SSH handler loads that path as it loads any other. An unreadable file is the existing
  "failed to read known hosts" case: its `-v` lines, then exit 60 when the key is checked, as
  an empty file gives.
- `KnownHostsFileMissingFailure`, its two message constants and the run-ending special case for it are
  gone; `--libcurl` no longer stops the source at `CURLOPT_SSH_KNOWNHOSTS`.
- The search order for an existing file is unchanged (ADR-0242). Only the Windows answer was measured
  against 8.23.0; the tool code is the same on Linux and macOS, so the same decision applies there.

## Consequences

A refused or unreachable scp or sftp host exits 7 on every platform whatever the home directory
holds. The outcome after a successful connection with no known-hosts file (exit 60 from the host key
check) follows libcurl's rule for an unreadable file; it was not measured against a real SSH server.
ADR-0242's exit-2 rule is superseded.
