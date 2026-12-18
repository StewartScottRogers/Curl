---
id: BL-6748
title: File a Fix task for each curl 8.24.0 bug fix Curl lacks and no upstream case covers
priority: Normal
assignee: Claude
pipeline: direct
depends-on: [BL-6747]
touches: [Documentation/Planning/Curl-8.24.0-Fixes.md]
requirement: none
created: 2026-12-16
completed: 2026-12-16
---
# BL-6748 — File a Fix task for each curl 8.24.0 bug fix Curl lacks and no upstream case covers


## Goal

Every curl 8.24.0 bug fix that changes what a user sees is in Curl already, or has a task.

## Context

ADR-1641 step 3. The gap office measures behaviour only through upstream's test cases, so a fix with no
case is invisible to it. `RELEASE-NOTES` in the 8.24.0 tarball lists about 450 fixes. Skip the ones
about curl's build, its own tests and documents, memory handling, and the TLS and SSH backends Curl
does not match. The rest are mostly under `tool*`, `cookie`, `hsts`, `http*`, `file`, `ftp`, `imap`,
`mqtt`, `pop3`, `smtp`, `tftp`, `urlapi`, `var`, `write-out` and `ws`.

For each one left, read the change between `curl-8_23_0` and `curl-8_24_0`, and check Curl's code or
run it. Examples with a visible result:

- `--rate` rejects trailing garbage
- fractional sizes such as `--max-filesize 1.3M` scale exactly
- an incomplete gzip, brotli or zstd stream is an error
- `-z` with a leading `-` accepts a `Last-Modified` equal to the given date
- `--etag-save` writes only after the transfer succeeds

Group fixes that share a library and a cause into one task, with narrow `touches` so lanes run them in
parallel. A fix an upstream case covers needs no task here if that case is in the vendored data
(BL-6747): the gap run files it.

## Acceptance criteria

- [x] `Documentation/Planning/Curl-8.24.0-Fixes.md` lists each fix that was not skipped, with one of: already in Curl (file and line), covered by upstream case test<n>, or the BL-#### filed for it.
- [x] The same document says which prefixes were skipped and why.
- [x] Each filed task quotes the upstream fix and names the exit code or output bytes expected.

## Notes

Read the 448 fixes of curl 8.24.0's RELEASE-NOTES against: the 29 cases BL-6747 took off the ratchet; a full ratchet run (every vendored case, `trx` read for the changed and new ones); probes of this build (`curl.exe` Debug at f5128df063) on loopback servers and `file://`, compared with curl 8.22.0 where a behaviour did not change. Result in `Documentation/Planning/Curl-8.24.0-Fixes.md`.

Filed (BL-6761 to BL-6788; BL-6760 is lane 1's FTP QUIT task): cookie parsing 6761, cookie localhost+proxy 6762, write-out --path-as-is 6763, variables 6764, config files 6765, empty --data-urlencode/--url-query 6766, IPFS+HSTS 6767, file:// 6768 and 6769, --libcurl mime 6770, FTP range 6771, SMTP dot-stuffing 6772, Alt-Svc 6773, -w JSON 6774, --no-clobber retry 6775, --etag-save 6776, CONNECT 407 6777, Digest 6778, SASL GSSAPI 6779, harness ports 6780, number arguments 6781, noproxy /0 6782, --remote-time 6783, MQTT 6784, probe tasks 6785 (CLI and protocols) and 6788 (Libcurl API), -J empty filename 6786, two-digit year 6787. Every one of the 29 cases is in one of them (listed in the document); 5033, 5036 and 5037 are in 6779.

Found by probe, with no upstream case the gap run can run: --max-time 1x and the like accepted (6781), noproxy 0.0.0.0/0 ignored (6782), a 304 re-dates an existing -R file (6783), MQTT CONNACK bytes unchecked (6784), year 70 read as 2070 (6787).

Upstream defects: none recorded. The Retry-After row of Known-Upstream-Curl-Defects.md said to go once 8.24.0 was the target (it exits 22 now, test5031 passes), so it is removed.

Doubtful: the first task BL-6761 was created as a scratch task and then filled in; its file name was renamed in Backlog before any commit (not through the script), so the slug matches the title. Cases 590, 594 and 1801 fail now and were not on the ratchet, left to the gap run. The "Not yet measured" fixes are BL-6785 and BL-6788, not verified here.

## Log

- 2026-12-16: Created.
- 2026-12-16: Backlog -> Doing. Criteria at claim: f5a1f1d3 efdc170d 6fed0585.
- 2026-12-16: Doing -> Done. Every curl 8.24.0 fix is in Curl, covered by an upstream case or filed as BL-6761 to BL-6788; document in Documentation/Planning/Curl-8.24.0-Fixes.md
