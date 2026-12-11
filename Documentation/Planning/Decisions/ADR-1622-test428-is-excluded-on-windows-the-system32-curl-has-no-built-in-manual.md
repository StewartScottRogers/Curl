# ADR-1622: Upstream case 428 is excluded on Windows because the System32 curl has no built-in manual

- Status: Accepted
- Date: 2026-12-11
- Decided by Claude under Stewart's delegation (BL-6255, GF-0102).

## Context

`Gap/Tools/Measure-ReferenceCrossCheck.ps1` runs upstream case 428 (`-K` file with
`--variable %FUNVALUE`) through the Windows reference curl 8.23.0 (`C:\Windows\System32\curl.exe`, Schannel)
and through Curl, without the case's `<setenv>` variables. Both exit 2 with the same four lines
("Variable 'FUNVALUE' import fail, not set", the config-file position, "variable expansion failure",
"option -K: variable expansion failure"). Only the last stderr line differs:

- reference: `curl: try 'curl --help' for more information`
- Curl: `curl: try 'curl --help' or 'curl --manual' for more information`

curl prints the `or 'curl --manual'` half only when it is built with the built-in manual
(`USE_MANUAL`). The System32 build is not; Curl is, and its `--manual` works (every upstream
`tests/data` case and the Linux and macOS reference builds expect the longer text). With the case's own
`<setenv>` the in-process harness passes it.

## Decision

Curl keeps the longer text. The difference comes from a build option of this one reference binary, not
from curl's behaviour (ADR-1611 class 2 does not apply: curl chose nothing here, the build omits the
manual). Dropping the half sentence would make Curl disagree with upstream's own expected output and
with the Linux and macOS references, and hide `--manual`, which Curl provides.

`behaviour:test428` is listed for platform `windows` in `Gap/Baselines/platform-exclusions.json` with
`decided:ADR-1622`. Linux and macOS still measure it.

## Consequences

- GF-0102's last failing item on Windows is excluded with this reason, as ADR-1282 does for builds
  without QUIC.
- If the Windows reference is replaced by a build with the manual, remove the entry.
