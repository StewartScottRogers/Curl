# ADR-2051: SMB session setup on macOS names the triple `curl -V` shows, not a static build's

- Status: Accepted
- Date: 2027-01-01
- Decided by Claude under Stewart's delegation (BL-7701)

## Context

curl ends its SMB `SESSION_SETUP_ANDX` request with `CURL_OS`, the host triple the build was configured for, and shows
the same triple on the first line of `curl -V`. Curl sends `aarch64-apple-darwin25.0.0` on macOS (ADR-0200) and shows it
in `-V` (ADR-0021).

Surl's port measurement (entry 41 of `Port-Board-Handoff.md`) compared Curl on `osx-arm64` with the stunnel/static-curl
build of curl 8.21.0, whose `-V` line says `aarch64-apple-darwin`. Its request is 6 bytes shorter; exit code and output
agree.

## Decision

Curl keeps `aarch64-apple-darwin25.0.0`.

- The string is a property of one build, not of curl: a build configured with `--host=aarch64-apple-darwin` names that,
  and a native configure on macOS names the Darwin version too.
- curl.se publishes no 8.24.0 build for macOS; the reference there is curl built from source on the machine.
- `-V` and SMB must name one triple, as they do in curl. Changing SMB alone would break that; changing both would change
  `-V` to follow a third party's build.

No macOS host was available on 2027-01-01, so no curl 8.24.0 was run there. A measurement of a native 8.24.0 build that
names another triple supersedes this record.

## Consequences

A comparison against the static build keeps showing this difference on `osx-arm64`. An SMB server sees a different
operating system name from that build's, and the same name as `curl -V` reports.
