# ADR-1901: A refused `--next` group and a drained `-F @-` form follow curl 8.24.0

- Status: Accepted (amends ADR-0958)
- Date: 2026-12-24
- Task: BL-7204 (STD-614, STD-615)
- Decided by Claude under Stewart's delegation

## Context

Measured on curl 8.24.0 (Windows):

- A later `--next` group with no URL (or with `-F` and `-d`) under `-Z`: no request is made. The refusal's lines
  are written, then `curl: (2) Failed initialization` and the `-w` output once per transfer of the earlier groups,
  and the exit code is 2. With more transfers than `--parallel-max`, some are performed first.
- Without `-Z`, when a failure stopped the run (`--fail-early`, a request-method conflict) the later group is never
  reached, so nothing is said about it.
- `-F f=@-` with two URLs: the second transfer connects. If it cannot, the exit code is the connect's (7). If it
  can, the request head and the form up to the part's data are sent, then exit 26, `read error getting mime data`.
  curl 8.22.0, which ADR-0958 measured, failed before sending with `client mime read EOF fail`.

## Decision

- `CurlCommandRunner.RunBeforeRefusedGroupAsync` follows the above. A `-Z` run with more transfers than
  `--parallel-max`, with a `-T` file or with an output option left over runs the earlier groups as before: curl's
  answer there depends on its scheduling, or ends the run before the refused group.
- A later transfer of a group whose form reads standard input sends a body declared as long as the first one that
  fails where the input would start (`MultipartFormBodyBuilder.FailingWhereStandardInputRanOut`).

## Consequences

- The two repros of STD-614 and the one of STD-615 behave as curl 8.24.0.
- Not modelled: a `-d` with `-I` conflict in a later group under `-Z`, where curl performs nothing and Curl has
  already started the earlier groups.
