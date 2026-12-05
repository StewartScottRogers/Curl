# ADR-1538: A hashed known-hosts entry narrows the host-key list only when libssh2 finds its key for the host

- Status: Accepted
- Date: 2026-12-03
- Decided by Claude under Stewart's delegation (BL-6285, upstream test3500).

## Context

Before connecting, curl narrows the SSH host-key algorithms to the type of the known-hosts entry that
names the host (`ssh_force_knownhost_key_type`, `lib/vssh/libssh2.c`). curl 8.21.0 could not read a
hashed name, so it took the first hashed entry whatever host it hashed (ADR-0262). curl 8.23.0 reads
`tests/libtest/test3500.pl`'s file, whose first line is an entry for another host with a key of the
other algorithm, and asks libssh2 instead: for a hashed entry it calls `libssh2_knownhost_checkp` for
the URL's host with the entry's own key and type, and narrows by the entry only when that is a match.

Measured 2026-12-03: the reference curl 8.23.0 (Schannel, libssh2 1.11.1) passes test3500 on Windows,
where it is on the RSA host key; Curl exited 79 (`libssh2 method 'ssh-ed25519' failed`) from the
unrelated `ssh-ed25519` entry.

## Decision

- `KnownHostsFile.FindNarrowingEntry` takes a hashed entry only when an entry of its key type that names
  the host (`[host]:port` first off port 22, then `host`) carries the same key; a plain entry is
  matched by name as before.
- The conformance harness gives case 3500 what upstream's `sshserver.pl` and Perl give it: the server's
  host public key as `%LOGDIR/server/curl_host_key.pub` (`UpstreamSshServer.HostPublicKeyFile`) written
  before a precheck runs, the `libssh2` feature on every platform (every reference build links
  libssh2), and `UpstreamTest3500Script` for `test3500.pl`, checked against real Perl's output.
- A `<tool>` named `cli_<words>` runs from the libtest table like a `lib<n>` one: `cli_ev_download`
  (case 2330) is ported as `CliEvDownload`.

## Consequences

Cases 2330 and 3500 pass and are on `PassingUpstreamCases.txt`. `KnownHostsFileTests` pin the new
narrowing, replacing the test that pinned 8.21.0's "any host" behaviour.
