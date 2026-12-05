# ADR-1531: HTTP upload resume fails with exit 43 `HTTP upload cannot be resumed`, as curl 8.23.0 does

- Status: Accepted
- Date: 2026-12-02
- Decided by Claude under Stewart's delegation (BL-6196, ADR-1528).

## Context

curl 8.22.0 resumed a `-T` upload from `-C N` with a `Content-Range`, and refused `-C N` beside `-d`/`-F` at
option time (exit 2). Upstream 8.23.0 cases 33, 426 and 1041 expect exit 43 and
`curl: (43) HTTP upload cannot be resumed` for `-T file -C 50`, `-d foobar -C 3` and `-T file -C -`, and case 1001
expects the Digest probe of a `-T` upload with `--range 0-4` to send `Content-Range: bytes 0-4/0` (the probe's
own length) before `bytes 0-4/5`. Only 8.22.0 was available to measure, so the upstream expectations are the pin.

## Decision

- `HttpUploadResume` fails an upload with a non-zero `-C` offset or `-C -` with exit 43 once connected, before
  any byte is sent; `-C 0` still uploads from the start. The 8.22.0 `Content-Range` arithmetic and the exit 18
  and exit 26 failures are removed.
- `-C N` (N above 0) beside `-d` or `-F` is refused at transfer setup with the same message and exit 43 in place
  of `cannot mix --continue-at with ...` and exit 2; `-s` still hides it.
- The Digest or NTLM probe of a request with `-r` sends `Content-Range: bytes R/0`, its own empty length.
