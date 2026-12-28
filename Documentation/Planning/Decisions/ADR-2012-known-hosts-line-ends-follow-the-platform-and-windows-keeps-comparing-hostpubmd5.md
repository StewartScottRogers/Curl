# ADR-2012: Known-hosts line ends follow the platform, and Windows keeps comparing `--hostpubmd5`

- Status: Accepted
- Date: 2026-12-27
- Decision: Decided by Claude under Stewart's delegation (BL-7495, fitness findings STD-577, STD-646 and STD-647)
- Amends: [ADR-0213](ADR-0213-ssh-host-keys-are-checked-as-curl-s-libssh2-build-checks-them-and-a-refusal-is-exit-60.md)

## Context

Measured on 2026-12-27 against OpenSSH on this computer with three builds of curl 8.24.0, all with libssh2 1.11.1:

- Linux: `curlimages/curl:8.24.0` (OpenSSL);
- official Windows: `curl-8.24.0_1-win64-mingw` (LibreSSL);
- Schannel Windows: Git for Windows 2.98.0-rc2 (WinCNG), the Windows reference of ADR-1641.

| Known-hosts file | Linux | Both Windows builds |
| --- | --- | --- |
| LF | accepted | accepted |
| CR LF, the key ending the line | exit 60, `host check 1` | accepted |
| a last CR without LF | exit 60 | exit 60 |

The official Windows and the Linux build also agree with that rule for these: CR LF after a comment is accepted on
both; a blank CR LF line ends the reading on Linux only; CR LF and LF entries together are accepted on both.
The `host check` line shows the key without its CR.

| `--hostpubmd5` | Linux | Official Windows | Schannel Windows |
| --- | --- | --- | --- |
| the right value | compared | exit 60, `MD5 fingerprint not available` | accepted, exit 0 |
| a wrong value | exit 60, `mismatch MD5 fingerprint` | exit 60, `MD5 fingerprint not available` | exit 60, `mismatch MD5 fingerprint` |

The first `-v` line names the private key file curl found: `--key`, else the first of `$HOME/.ssh/id_rsa`,
`$HOME/.ssh/id_dsa`, `id_rsa` and `id_dsa` that exists, else `''`.

## Decision

1. `KnownHostsFile.LoadAsync` turns CR LF into LF on Windows only, as a text-mode read does. Elsewhere, and for a CR
   without LF, the CR stays on its line. ADR-0213's leniency off Windows ends: Curl accepted a host key curl refuses.
2. The first `-v` line names the default key file found.
3. `--hostpubmd5` is compared on every platform, as before. The official Windows build cannot compute the
   fingerprint, but the platform's reference, the Schannel build, compares it, and so do upstream's own cases
   664 and 665, which need exit 0 for the right value. A wrong value is refused by every build and by Curl.

## Consequences

- A CR LF known-hosts file copied to Linux or macOS makes Curl exit 60, as curl does.
- On Windows, STD-647's difference from the official build stays: the message for a wrong value, and exit 0 for the
  right one. Do not file it again.
- The jump host of the SSH jump extension reads its known-hosts file by the same rule.

## Alternatives considered

- Refuse every `--hostpubmd5` on Windows. Rejected: it copies a limit of one build's cryptography library, breaks
  scripts that pin the right key, and differs from the Schannel build.
